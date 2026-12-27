using System;

/// <summary>Where a player stood at one moment.</summary>
public sealed class CwSeenAt
{
    public float Time;
    public Vector3 Feet;
    public Vector3 Eye;
    public Vector3 Head;
    /// <summary>Moving over the ground at a sprint.</summary>
    public bool Ran;
    /// <summary>What the player's own machine says it wants to do.</summary>
    public bool WantsRun;
}

public sealed class CwHitCheckState
{
    public CwHitCheck Instance;
}

/// <summary>
/// Host: remembers where every player just was. A shooter with a high ping aims at where a target stood a moment ago,
/// so a hit they report is measured against that instead of where the target has got to since.
/// </summary>
public sealed class CwHitCheck : Component
{
    private const float Kept = 0.5f;
    /// <summary>From the middle of the body to an outstretched arm, with some room for the time between two looks.</summary>
    private const float BodyReach = 28f;
    private const float HeadReach = 16f;

    private static readonly CwHitCheckState State = new();
    private readonly Dictionary<PlayerController, List<CwSeenAt>> _seen = new();

    protected override void OnAwake() => State.Instance = this;

    protected override void OnFixedUpdate()
    {
        if ( !Networking.IsHost ) return;

        foreach ( var gone in _seen.Keys.Where( x => !x.IsValid() ).ToArray() ) _seen.Remove( gone );
        foreach ( var player in Scene.GetAllComponents<PlayerController>() )
        {
            if ( !_seen.TryGetValue( player, out var places ) ) _seen[player] = places = new List<CwSeenAt>();
            places.RemoveAll( x => Time.Now - x.Time > Kept );
            var place = new CwSeenAt { Time = Time.Now, Feet = player.WorldPosition, Eye = player.EyePosition, Head = player.EyePosition };
            // The eye is not in the head of someone crouching or looking down
            if ( player.Renderer.IsValid() && player.Renderer.TryGetBoneTransform( "head", out var bone ) ) place.Head = bone.Position;
            float sprint = SprintSpeed( player );
            place.WantsRun = player.WishVelocity.WithZ( 0f ).Length > sprint;
            // Over a tenth of a second, because one tick to the next is uneven for a remote player
            var before = places.LastOrDefault( x => Time.Now - x.Time >= 0.1f );
            place.Ran = before != null && player.IsOnGround
                && ((place.Feet - before.Feet) / (Time.Now - before.Time) - player.GroundVelocity).WithZ( 0f ).Length > sprint;
            places.Add( place );
        }
    }

    /// <summary>
    /// How far back a shooter's screen may be: there and back, plus the smoothing of other players' movement and some unevenness.
    /// Connection.Ping is one way, half a round trip. shortcut: fair up to about 250 ms round trip, raise the cap and Kept for slower players.
    /// </summary>
    public static float SecondsBack( float pingMs ) => MathF.Min( 0.45f, MathF.Max( 0f, pingMs ) * 0.002f + 0.2f );

    /// <summary>CW 2.0's RunStateVelocity.</summary>
    // shortcut: walk speeds are not networked, so a gamemode that changes them has to do it on the host too
    public static float SprintSpeed( PlayerController player ) => player.WalkSpeed * 1.2f;

    /// <summary>Host: whether this player has been sprinting for long enough that no lag explains a shot.</summary>
    public static bool IsSprinting( PlayerController player )
    {
        if ( !State.Instance.IsValid() || !State.Instance._seen.TryGetValue( player, out var places ) || places.Count == 0 ) return false;
        return HasSprinted( places, Time.Now );
    }

    public static bool HasSprinted( List<CwSeenAt> places, float now )
    {
        if ( now - places[0].Time < 0.4f || places.Any( x => now - x.Time <= 0.25f && !x.Ran ) ) return false;
        // Positions arrive later than the shot, so someone who just stopped still seems to run. Someone who runs without ever wanting to is lying.
        return places.Last().WantsRun || places.All( x => x.Ran && !x.WantsRun );
    }

    /// <summary>Whether this point was on the player at any moment in the last <paramref name="seconds"/>.</summary>
    public static bool WasThere( PlayerController player, Vector3 point, float seconds, bool head )
    {
        if ( !State.Instance.IsValid() || !State.Instance._seen.TryGetValue( player, out var places ) ) return false;
        return places.Any( x => Time.Now - x.Time <= seconds && Fits( x, point, head ) );
    }

    public static bool Fits( CwSeenAt place, Vector3 point, bool head )
    {
        if ( head ) return MathF.Min( point.Distance( place.Head ), point.Distance( place.Eye ) ) < HeadReach;
        var up = place.Eye + Vector3.Up * 8f - place.Feet;
        float along = Math.Clamp( Vector3.Dot( point - place.Feet, up ) / MathF.Max( 1f, up.LengthSquared ), 0f, 1f );
        return point.Distance( place.Feet + up * along ) < BodyReach;
    }
}
