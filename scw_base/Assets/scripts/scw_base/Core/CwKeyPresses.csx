/// <summary>How far one control's press has come.</summary>
public sealed class CwKeyTrack
{
    /// <summary>All its buttons are down, and the last of them went down while SCW was looking.</summary>
    public bool Held;
    /// <summary>Something else used this press, so it does nothing until its buttons are pressed again.</summary>
    public bool Spent;
    /// <summary>Acts when let go, because holding on or another button would mean something else.</summary>
    public bool Waiting;
    /// <summary>It has acted, and its buttons are still down.</summary>
    public bool Acted;
    /// <summary>It acts in this frame.</summary>
    public bool Acts;
    /// <summary>This is the second press of two.</summary>
    public bool Second;
    public float Since;
    public float LastPress = float.NegativeInfinity;
}

public sealed class CwKeyPressState
{
    public readonly Dictionary<string, CwKeyTrack> Tracks = new();
    public List<CwBind> Order;
    public int OrderVersion = -1;
    public float Time = float.NegativeInfinity;
    /// <summary>When "@attack1" and "@attack2" were last pressed.</summary>
    public readonly Dictionary<string, float> Clicked = new();
    public readonly List<string> TakenClicks = new();
}

/// <summary>
/// Works out once a frame which of the <see cref="CwBinds"/> act. A plain press acts at once, unless a hold or a longer
/// combination uses the same key: then it acts when the key is let go, if neither happened.
/// </summary>
public static class CwKeyPresses
{
    public const float HoldSeconds = 0.35f;
    public const float DoubleSeconds = 0.3f;
    /// <summary>People press a click and a key at once, so either may come this much earlier.</summary>
    private const float TogetherSeconds = 0.25f;
    /// <summary>How long a click waits for the other button before it aims.</summary>
    private const float ClickSeconds = 0.08f;

    private static readonly string[] Clicks = { "@attack1", "@attack2" };
    private static readonly CwKeyPressState State = new();

    public static bool Acts( string id )
    {
        Update();
        return Track( id ).Acts;
    }

    public static bool Holds( string id )
    {
        Update();
        var track = Track( id );
        return track.Held && !track.Spent && (track.Acted || CwBinds.Kind( id ) == CwPressKind.Press);
    }

    public static bool TakesClick( string action )
    {
        Update();
        return State.TakenClicks.Contains( "@" + action );
    }

    public static bool MayCombine( string action )
    {
        Update();
        var click = "@" + action;
        return CwBinds.IsDown( click ) && SinceClick( click ) < ClickSeconds
            && Order().Any( x => CwBinds.Keys( x.Id ).IsCombination && CwBinds.Keys( x.Id ).Buttons.Any( y => CwBinds.Same( y, click ) ) );
    }

    private static void Update()
    {
        float now = Time.Now;
        if ( now == State.Time ) return;
        // After a while without an SCW weapon, a key that is already down was not meant for this one
        if ( now - State.Time > 0.25f ) State.Tracks.Clear();
        State.Time = now;

        foreach ( var click in Clicks )
        {
            if ( Input.Pressed( click.Substring( 1 ) ) ) State.Clicked[click] = now;
            if ( !CwBinds.IsDown( click ) ) State.TakenClicks.Remove( click );
        }

        // The engine sends no key presses while a text field has focus or a new key is being picked
        bool blocked = SpawnMenuHost.IsOpen;
        // Longest first, so that a combination comes before its single keys
        foreach ( var bind in Order() ) Step( bind.Id, now, blocked );
    }

    private static void Step( string id, float now, bool blocked )
    {
        var keys = CwBinds.Keys( id );
        var track = Track( id );
        track.Acts = false;
        track.Second = false;
        if ( blocked ) track.Spent = true;

        if ( !keys.Buttons.All( x => CwBinds.IsDown( x ) ) )
        {
            if ( track.Held && track.Waiting && !track.Spent ) track.Acts = true;
            track.Held = false;
            track.Waiting = false;
            track.Acted = false;
            return;
        }

        if ( keys.Buttons.Any( x => CwBinds.IsPressed( x ) ) && IsInOrder( keys ) ) Press( id, keys, track, now, blocked );

        if ( keys.Kind != CwPressKind.Hold || !track.Held || track.Spent || track.Acted || now - track.Since < HoldSeconds ) return;
        Act( track );
        foreach ( var other in Order() )
            if ( CwBinds.Kind( other.Id ) != CwPressKind.Hold && CwBinds.SameButtons( CwBinds.Keys( other.Id ), keys ) ) Spend( Track( other.Id ) );
    }

    private static void Press( string id, CwBindKeys keys, CwKeyTrack track, float now, bool blocked )
    {
        bool second = now - track.LastPress < DoubleSeconds;
        track.LastPress = second ? float.NegativeInfinity : now;
        track.Held = true;
        track.Waiting = false;
        track.Acted = false;
        track.Since = now;
        track.Spent = blocked;
        if ( blocked ) return;

        foreach ( var bind in Order() )
        {
            if ( bind.Id == id ) continue;
            var other = CwBinds.Keys( bind.Id );
            var its = Track( bind.Id );
            // A longer combination has this key, or one of these keys already did something by being held
            bool isTaken = other.Buttons.Length > keys.Buttons.Length ? its.Held && !its.Spent && CwBinds.Contains( keys, other )
                : other.Buttons.Length < keys.Buttons.Length && its.Held && its.Acted && CwBinds.Contains( other, keys );
            // The double press on the same key acts instead
            if ( !isTaken && keys.Kind == CwPressKind.Press && its.Second ) isTaken = CwBinds.SameButtons( keys, other );
            if ( !isTaken ) continue;
            Spend( track );
            return;
        }

        if ( keys.IsCombination ) TakeKeys( keys );

        if ( keys.Kind == CwPressKind.Hold || (keys.Kind == CwPressKind.Double && !second) ) return;
        track.Second = second && keys.Kind == CwPressKind.Double;
        if ( MustWait( id, keys ) ) track.Waiting = true;
        else Act( track );
    }

    private static void Act( CwKeyTrack track )
    {
        track.Acts = true;
        track.Acted = true;
    }

    private static void Spend( CwKeyTrack track )
    {
        track.Spent = true;
        track.LastPress = float.NegativeInfinity;
    }

    // The single keys of a combination do nothing more until they are pressed again
    private static void TakeKeys( CwBindKeys keys )
    {
        foreach ( var bind in Order() )
        {
            var other = CwBinds.Keys( bind.Id );
            if ( other.Buttons.Length < keys.Buttons.Length && CwBinds.Contains( other, keys ) ) Spend( Track( bind.Id ) );
        }

        // A click that has long been aiming or shooting goes on doing so
        foreach ( var click in Clicks )
            if ( SinceClick( click ) < TogetherSeconds && !State.TakenClicks.Contains( click ) && keys.Buttons.Any( x => CwBinds.Same( x, click ) ) )
                State.TakenClicks.Add( click );

        // The player controller looks at Use after the weapon. It has seen it already when Use went down first.
        if ( keys.Buttons.Any( x => CwBinds.IsPressed( x ) && CwBinds.Same( x, "@use" ) ) ) Input.ReleaseAction( "use" );
    }

    private static bool MustWait( string id, CwBindKeys keys )
    {
        foreach ( var bind in Order() )
        {
            if ( bind.Id == id ) continue;
            var other = CwBinds.Keys( bind.Id );
            if ( other.Kind == CwPressKind.Hold && CwBinds.SameButtons( keys, other ) ) return true;
            // Not for the launcher while already aiming: it needs a new click
            if ( other.Buttons.Length > keys.Buttons.Length && CwBinds.Contains( keys, other )
                && (!StartsWithKey( other ) || !CwBinds.IsDown( other.Buttons[^1] ) || IsInOrder( other )) ) return true;
        }
        return false;
    }

    // The launcher's default, Use and then aim: with the other order allowed, Use while aiming would never be the bipod or high ready.
    // Combinations the player picks work in any order.
    private static bool StartsWithKey( CwBindKeys keys ) => keys.IsCombination && keys.Buttons[0].StartsWith( "@" );

    private static bool IsInOrder( CwBindKeys keys ) => !StartsWithKey( keys ) || SinceClick( keys.Buttons[^1] ) < TogetherSeconds;

    private static float SinceClick( string click ) => State.Clicked.TryGetValue( click, out var at ) ? State.Time - at : float.PositiveInfinity;

    private static CwKeyTrack Track( string id )
    {
        if ( !State.Tracks.ContainsKey( id ) ) State.Tracks[id] = new CwKeyTrack();
        return State.Tracks[id];
    }

    // What the gun in hand can do: without a launcher, its combination must not hold up Use
    private static IEnumerable<CwBind> Order()
    {
        if ( State.Order == null || State.OrderVersion != CwBinds.GetVersion() )
        {
            State.OrderVersion = CwBinds.GetVersion();
            State.Order = CwBinds.WithReload.Where( x => CwBinds.IsSet( x.Id ) )
                .OrderByDescending( x => CwBinds.Keys( x.Id ).Buttons.Length )
                .ThenByDescending( x => (int)CwBinds.Kind( x.Id ) ).ToList();
            State.Tracks.Clear();
        }
        var gun = CwWeaponBase.Shared.LocalActiveWeapon;
        bool hasLauncher = gun.IsValid() && gun.HasLauncher;
        return State.Order.Where( x => hasLauncher || x.Id != CwBinds.Launcher );
    }
}
