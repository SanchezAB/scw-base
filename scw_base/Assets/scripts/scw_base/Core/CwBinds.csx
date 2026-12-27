using System;

public enum CwPressKind
{
    Press,
    Hold,
    Double,
}

/// <summary>One thing SCW does on a key press.</summary>
public sealed class CwBind
{
    public string Id { get; set; }
    public string Title { get; set; }
    /// <summary>Buttons joined by "+", after "hold:" or "double:" when it is not a plain press. "@use" is whatever the player has the game's Use on.</summary>
    public string Default { get; set; }
}

public sealed class CwBindKeys
{
    public CwPressKind Kind { get; set; }
    public string[] Buttons { get; set; }
    public bool IsCombination => Buttons.Length > 1;
}

public sealed class CwBindState
{
    public Dictionary<string, string> Saved;
    public readonly Dictionary<string, CwBindKeys> Keys = new();
    /// <summary>Goes up with every change, for panels that show keys.</summary>
    public int Version;
}

/// <summary>
/// The keys of SCW's own controls, saved for this player in <c>scw_controls.json</c>. Read them only through here, and show
/// them with <see cref="Label"/>. Shooting, aiming, reloading, Use and sprinting are the game's own actions.
/// When a press, a hold or a combination acts is worked out in <see cref="CwKeyPresses"/>.
/// </summary>
public sealed class CwBinds
{
    private const string FileName = "scw_controls.json";
    private const string HoldPrefix = "hold:";
    private const string DoublePrefix = "double:";

    public const string Menu = "menu";
    public const string FireMode = "firemode";
    public const string Laser = "laser";
    public const string Launcher = "launcher";
    public const string Bipod = "bipod";
    public const string HighReady = "highready";
    public const string CheckAmmo = "checkammo";
    public const string ZoomIn = "zoomin";
    public const string ZoomOut = "zoomout";
    public const string QuickGrenade = "quickgrenade";
    /// <summary>The game's own reload key. Not on the Controls page, but it shares its key with holds and combinations.</summary>
    public const string Reload = "reload";

    public static readonly List<CwBind> All = new()
    {
        new CwBind { Id = Menu, Title = "Customise weapon", Default = "t" },
        new CwBind { Id = FireMode, Title = "Fire mode", Default = "b" },
        new CwBind { Id = Laser, Title = "Laser", Default = "l" },
        new CwBind { Id = Launcher, Title = "Grenade launcher", Default = "@use+@attack2" },
        new CwBind { Id = QuickGrenade, Title = "Quick grenade", Default = "h" },
        new CwBind { Id = Bipod, Title = "Bipod", Default = "@use" },
        new CwBind { Id = HighReady, Title = "High ready (while aiming)", Default = "double:@use" },
        new CwBind { Id = CheckAmmo, Title = "Check ammo", Default = "hold:@reload" },
        new CwBind { Id = ZoomIn, Title = "Scope zoom in", Default = "MWHEELUP" },
        new CwBind { Id = ZoomOut, Title = "Scope zoom out", Default = "MWHEELDOWN" },
    };

    /// <summary>With the reload key, which players change in the game's settings.</summary>
    public static readonly List<CwBind> WithReload = new( All ) { new CwBind { Id = Reload, Title = "Reload", Default = "@reload" } };

    private static readonly CwBindState State = new();

    public static int GetVersion() => State.Version;

    // --- Reading ---

    /// <summary>The frame it acts: pressed, held long enough, or pressed twice, whichever the player chose.</summary>
    public static bool Pressed( string id ) => CwKeyPresses.Acts( id );

    /// <summary>From when it acts until its buttons are let go.</summary>
    public static bool Down( string id ) => CwKeyPresses.Holds( id );

    /// <summary>A combination uses up this click ("attack1" or "attack2"), until the button is let go.</summary>
    public static bool TakesClick( string action ) => CwKeyPresses.TakesClick( action );

    /// <summary>This click is so fresh that the other button of a combination may still follow.</summary>
    public static bool MayCombine( string action ) => CwKeyPresses.MayCombine( action );

    public static bool IsDefault( string id ) => !Load().ContainsKey( id );

    public static bool IsSet( string id ) => Keys( id ).Buttons.Length > 0;

    // The wheel goes up and down again within one frame, so the engine's key state never shows it
    private static float Wheel( string button ) => button == "MWHEELUP" ? Input.MouseWheel.y : button == "MWHEELDOWN" ? -Input.MouseWheel.y : 0f;

    public static bool IsPressed( string button )
        => button.StartsWith( "@" ) ? Input.Pressed( button.Substring( 1 ) ) : Wheel( button ) > 0f || Input.Keyboard.Pressed( button );

    public static bool IsDown( string button )
        => button.StartsWith( "@" ) ? Input.Down( button.Substring( 1 ) ) : Wheel( button ) > 0f || Input.Keyboard.Down( button );

    // --- Showing ---

    /// <summary>The buttons as the player knows them, such as "Hold R", or nothing when it has none.</summary>
    public static string Label( string id )
    {
        var keys = Keys( id );
        var names = string.Join( " + ", keys.Buttons.Select( x => Name( x ) ) );
        if ( names == "" || keys.Kind == CwPressKind.Press ) return names;
        return keys.Kind == CwPressKind.Hold ? $"Hold {names}" : $"{names} ×2";
    }

    /// <summary>The key the player has a game action on, such as "reload".</summary>
    public static string ActionLabel( string action ) => Name( "@" + action );

    private static string Name( string button )
    {
        if ( button.StartsWith( "@" ) ) return (Input.GetButtonOrigin( button.Substring( 1 ) ) ?? button.Substring( 1 )).ToUpperInvariant();
        if ( button == "MWHEELUP" ) return "WHEEL UP";
        if ( button == "MWHEELDOWN" ) return "WHEEL DOWN";
        // shortcut: these are the engine's US key names, a script cannot ask for the name on the player's own layout
        return button.Replace( "KP_", "KEYPAD " ).ToUpperInvariant();
    }

    /// <summary>What else happens on these buttons: other SCW controls, and the game's own actions.</summary>
    public static List<string> AlsoUsedBy( string id )
    {
        var found = new List<string>();
        var keys = Keys( id );
        if ( keys.Buttons.Length == 0 ) return found;

        foreach ( var bind in WithReload )
        {
            // Bipod and high ready share Use on purpose
            if ( bind.Id == id || (IsDefault( id ) && IsDefault( bind.Id )) ) continue;
            var other = Keys( bind.Id );
            // A hold and a tap on one key keep out of each other's way. A double press does not: its first press is a press.
            if ( keys.Kind != other.Kind && (keys.Kind == CwPressKind.Hold || other.Kind == CwPressKind.Hold) ) continue;
            if ( SameButtons( keys, other ) ) found.Add( bind.Title );
        }

        // The game's own actions, and the wheel, which zooming keeps from changing weapon
        if ( IsDefault( id ) && keys.Buttons.Any( x => x.StartsWith( "@" ) || x.StartsWith( "MWHEEL" ) ) ) return found;
        // Shift+G also does what the game does on G
        var actions = new List<InputAction>( Input.Keyboard.GetBoundActions( keys.Buttons ) );
        foreach ( var button in keys.Buttons ) actions.AddRange( Input.Keyboard.GetBoundActions( new List<string> { button } ) );
        foreach ( var action in actions )
        {
            if ( IsHandled( id, keys, action ) ) continue;
            var title = string.IsNullOrEmpty( action.Title ) ? action.Name : action.Title;
            if ( title.StartsWith( "#" ) ) title = Game.Language.GetPhrase( title.Substring( 1 ) );
            if ( !found.Contains( $"{title} (game)" ) ) found.Add( $"{title} (game)" );
        }
        return found;
    }

    // Game actions that SCW keeps from happening too, and in a combination those nobody minds: Shift is for that
    private static bool IsHandled( string id, CwBindKeys keys, InputAction action )
    {
        var name = action.Name.ToLowerInvariant();
        if ( name == Reload ) return true;
        // Off while a gun is in hand, and of these only the menu also opens on a grenade
        if ( name == "flashlight" ) return id != Menu;
        return keys.IsCombination && (name == "attack2" || action.GroupName == "Movement");
    }

    /// <summary>Whether two buttons are the same key, also when one is a game action such as "@use".</summary>
    public static bool Same( string a, string b )
    {
        if ( string.Equals( a, b, StringComparison.OrdinalIgnoreCase ) ) return true;
        if ( a.StartsWith( "@" ) == b.StartsWith( "@" ) ) return false;
        var action = a.StartsWith( "@" ) ? a : b;
        var key = a.StartsWith( "@" ) ? b : a;
        return Input.Keyboard.GetBoundActions( new List<string> { key } ).Any( x => string.Equals( "@" + x.Name, action, StringComparison.OrdinalIgnoreCase ) );
    }

    /// <summary>Whether every button of the first is also one of the second.</summary>
    public static bool Contains( CwBindKeys small, CwBindKeys large )
        => small.Buttons.Length > 0 && small.Buttons.Length <= large.Buttons.Length && small.Buttons.All( x => large.Buttons.Any( y => Same( x, y ) ) );

    public static bool SameButtons( CwBindKeys a, CwBindKeys b ) => a.Buttons.Length == b.Buttons.Length && Contains( a, b );

    // --- Changing ---

    /// <summary>Null when a player can use these buttons, else why not.</summary>
    public static string Refusal( IReadOnlyList<string> buttons )
    {
        if ( buttons.Any( x => IsReserved( x ) ) ) return "The game keeps Esc and F1 to F12 for itself. Press something else.";
        if ( buttons.Count == 1 && (Same( buttons[0], "@attack1" ) || Same( buttons[0], "@attack2" )) )
            return "The shoot and aim buttons only work together with another key, such as E.";
        return null;
    }

    // Seen in the engine's InputContext.IsReservedButton: they can be picked, but a script never sees them pressed
    private static bool IsReserved( string button )
    {
        var name = button.ToUpperInvariant();
        if ( name == "ESCAPE" ) return true;
        for ( int i = 1; i <= 12; i++ )
            if ( name == $"F{i}" ) return true;
        return false;
    }

    /// <summary>New buttons, pressed the way the control already was.</summary>
    public static void Set( string id, IReadOnlyList<string> buttons )
    {
        var picked = new CwBindKeys { Buttons = buttons.ToArray() };
        // Picking the default's own buttons gives the default ones back, which follow the game's key settings
        var original = Parse( Find( id ).Default );
        Save( id, SameButtons( picked, original ) ? original.Buttons : picked.Buttons, Keys( id ).Kind );
    }

    /// <summary>Whether it can be held or pressed twice, which the wheel cannot.</summary>
    public static bool CanSetKind( string id ) => IsSet( id ) && !Keys( id ).Buttons.Any( x => x.StartsWith( "MWHEEL" ) );

    public static CwPressKind Kind( string id ) => Keys( id ).Kind;

    public static void SetKind( string id, CwPressKind kind ) => Save( id, Keys( id ).Buttons, kind );

    /// <summary>Leaves it without a key.</summary>
    public static void Clear( string id ) => Save( id, new string[0], CwPressKind.Press );

    public static void Reset( string id )
    {
        Load().Remove( id );
        Write();
    }

    public static void ResetAll()
    {
        Load().Clear();
        Write();
    }

    private static void Save( string id, string[] buttons, CwPressKind kind )
    {
        var prefix = kind == CwPressKind.Hold ? HoldPrefix : kind == CwPressKind.Double ? DoublePrefix : "";
        var value = buttons.Length == 0 ? "" : prefix + string.Join( "+", buttons );
        if ( value == Find( id ).Default ) Load().Remove( id );
        else Load()[id] = value;
        Write();
    }

    private static void Write()
    {
        State.Keys.Clear();
        State.Version++;
        FileSystem.Data.WriteJson( FileName, State.Saved );
    }

    private static CwBind Find( string id ) => WithReload.First( x => x.Id == id );

    public static CwBindKeys Keys( string id )
    {
        if ( !State.Keys.ContainsKey( id ) ) State.Keys[id] = Parse( IsDefault( id ) ? Find( id ).Default : Load()[id] );
        return State.Keys[id];
    }

    private static CwBindKeys Parse( string value )
    {
        var kind = value.StartsWith( HoldPrefix ) ? CwPressKind.Hold : value.StartsWith( DoublePrefix ) ? CwPressKind.Double : CwPressKind.Press;
        var buttons = value.Substring( kind == CwPressKind.Hold ? HoldPrefix.Length : kind == CwPressKind.Double ? DoublePrefix.Length : 0 );
        return new CwBindKeys { Kind = kind, Buttons = buttons.Split( "+", StringSplitOptions.RemoveEmptyEntries ) };
    }

    private static Dictionary<string, string> Load()
    {
        if ( State.Saved != null ) return State.Saved;

        State.Saved = new();
        try
        {
            if ( !FileSystem.Data.FileExists( FileName ) ) return State.Saved;
            foreach ( var pair in FileSystem.Data.ReadJson<Dictionary<string, string>>( FileName ) )
                if ( All.Any( x => x.Id == pair.Key ) && IsUsable( pair.Key, pair.Value ) ) State.Saved[pair.Key] = pair.Value;
        }
        catch ( Exception e )
        {
            Log.Warning( $"SCW: {FileName} could not be read, using the default keys. {e.Message}" );
        }
        return State.Saved;
    }

    // shortcut: a misspelled key name in a hand-edited file is kept, never fires and shows on the page; scripts cannot look names up
    private static bool IsUsable( string id, string value )
    {
        if ( value == null ) return false;
        if ( value == "" ) return true;
        var own = Parse( Find( id ).Default ).Buttons;
        var buttons = Parse( value ).Buttons;
        return buttons.Length == value.Split( "+" ).Length
            && buttons.All( x => x.Trim() == x && x != "" && !x.Contains( ':' ) && (!x.StartsWith( "@" ) || own.Contains( x )) && !IsReserved( x ) );
    }
}
