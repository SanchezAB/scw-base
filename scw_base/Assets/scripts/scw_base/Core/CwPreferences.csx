using System;

/// <summary>Colour of the glowing dot in red dot and holographic sights.</summary>
public enum CwReticleColor
{
    Red,
    Green,
    Blue,
    Yellow,
}

public enum CwCrosshairColor
{
    White,
    Green,
    Red,
    Yellow,
    Blue,
}

/// <summary>Size of the picture a magnified scope draws, which is a second view of the world.</summary>
public enum CwScopeQuality
{
    Low,
    Medium,
    High,
}

/// <summary>A small number table saved in the game's data folder. Scripts cannot reach Game.Cookies or convars.</summary>
public sealed class CwDataFile
{
    public static Dictionary<string, float> Load( string fileName )
    {
        if ( !FileSystem.Data.FileExists( fileName ) ) return new();
        var saved = FileSystem.Data.ReadJsonOrDefault<Dictionary<string, float>>( fileName );
        if ( saved == null ) KeepDamaged( fileName );
        return saved ?? new();
    }

    /// <summary>Copies a file that could not be read, because the next save replaces it.</summary>
    // Its own method, because scripts cannot have a generic Load for every kind of file
    public static void KeepDamaged( string fileName )
    {
        var copy = fileName.Replace( ".json", "_damaged.json" );
        FileSystem.Data.WriteAllText( copy, FileSystem.Data.ReadAllText( fileName ) );
        CwRegistry.Warn( $"{fileName} could not be read, so it starts empty. The old file is kept as {copy}." );
    }
}

public sealed class CwPreferenceState
{
    public Dictionary<string, float> Values;
    // Toggle aim
    public CwWeaponBase AimWeapon;
    public bool AimOn;
}

/// <summary>
/// This player's own SCW settings, saved to <c>scw_preferences.json</c>. Nothing here is sent to the server or
/// changes how a weapon performs; anything that does belongs in <see cref="CwServerRules"/>.
/// </summary>
public sealed class CwPreferences
{
    private const string FileName = "scw_preferences.json";
    private static readonly CwPreferenceState State = new();

    [Property, Title( "Mouse" ), Group( "Sensitivity" ), Order( 0 ), Range( 0.1f, 3f ), Step( 0.05f )]
    public float Sensitivity
    {
        get => Get( "sensitivity", 1f );
        set => Set( "sensitivity", Math.Clamp( value, 0.1f, 3f ) );
    }

    [Property, Title( "Aiming (x)" ), Group( "Sensitivity" ), Description( "Multiplies the mouse sensitivity while you aim with iron sights, red dots and scopes below 3x." ), Order( 1 ), Range( 0.1f, 2f ), Step( 0.05f )]
    public float AimSensitivity
    {
        get => Get( "aim", 1f );
        set => Set( "aim", Math.Clamp( value, 0.1f, 2f ) );
    }

    [Property, Title( "Scope (x)" ), Group( "Sensitivity" ), Description( "Multiplies the mouse sensitivity behind scopes of 3x and up. Aiming does not count there." ), Order( 2 ), Range( 0.1f, 3f ), Step( 0.05f )]
    public float ScopeSensitivity
    {
        get => Get( "scope", 1f );
        set => Set( "scope", Math.Clamp( value, 0.1f, 3f ) );
    }

    [Property, Title( "Toggle aim" ), Description( "Press to aim instead of holding." ), Group( "Controls" ), Order( 3 )]
    public bool ToggleAim
    {
        get => AimToggles();
        set => Set( "toggleaim", value );
    }

    [Property, Title( "Toggle sprint" ), Description( "Press run once to sprint. Press it again or stop moving to end it. Works while an SCW weapon is out." ), Group( "Controls" ), Order( 4 )]
    public bool ToggleSprint { get => TogglesSprint(); set => Set( "togglesprint", value ); }

    [Property, Title( "Automatic reload" ), Description( "An empty gun reloads by itself. It waits while you sprint or stand against a wall." ), Group( "Controls" ), Order( 5 )]
    public bool AutoReload { get => AutoReloads(); set => Set( "autoreload", value ); }

    [Property, Title( "Dot colour" ), Description( "For red dot and holographic sights. A colour you picked for one sight in the customise menu is used instead of this." ), Group( "Sights" ), Order( 10 )]
    public CwReticleColor ReticleColor
    {
        get => (CwReticleColor)(int)Get( "reticle", 0f );
        set => Set( "reticle", (int)value );
    }

    [Button( "Use this colour on every sight" ), Group( "Sights" ), Order( 11 )]
    public void ClearSightColors() => Forget( x => x.StartsWith( "reticle_" ) );

    /// <summary>Everything on the Preferences page back to its default. Colours picked per sight and laser in the customise menu stay.</summary>
    public static void ResetAll() => Forget( x => !x.StartsWith( "reticle_" ) && !x.StartsWith( "laser_" ) );

    private static void Forget( Func<string, bool> which )
    {
        // Loads the file if nothing has yet
        Get( "reticle", 0f );
        foreach ( var key in State.Values.Keys.Where( which ).ToList() ) State.Values.Remove( key );
        FileSystem.Data.WriteJson( FileName, State.Values );
    }

    [Property, Title( "Scope quality" ), Description( "Applies the next time you draw the weapon." ), Group( "Sights" ), Order( 12 )]
    public CwScopeQuality ScopeQuality
    {
        get => (CwScopeQuality)(int)Get( "scopequality", 2f );
        set => Set( "scopequality", (int)value );
    }

    [Property, Title( "Blur while aiming" ), Description( "Blurs the edges of the screen while you aim." ), Group( "Sights" ), Order( 13 )]
    public bool AimBlur { get => IsOn( "aimblur" ); set => Set( "aimblur", value ); }

    [Property, Title( "Crosshair" ), Group( "Crosshair" ), Order( 15 )]
    public bool ShowCrosshair { get => IsOn( "crosshair" ); set => Set( "crosshair", value ); }

    [Property, Title( "Colour" ), Group( "Crosshair" ), Order( 16 )]
    public CwCrosshairColor CrosshairColor
    {
        get => (CwCrosshairColor)(int)Get( "crosshaircolor", 0f );
        set => Set( "crosshaircolor", (int)value );
    }

    [Property, Title( "Size (x)" ), Description( "Size of the lines. The gap still shows where bullets can go." ), Group( "Crosshair" ), Order( 17 ), Range( 0.5f, 2f ), Step( 0.05f )]
    public float CrosshairSize { get => CrosshairScale(); set => Set( "crosshairsize", Math.Clamp( value, 0.5f, 2f ) ); }

    [Property, Title( "SCW HUD" ), Description( "Switches the ammo tag, health and messages together. Off shows the game's own HUD. The crosshair and hitmarker have their own switches." ), Group( "HUD" ), Order( 20 )]
    public bool ShowHud
    {
        get => HudShown();
        set => Set( "hud", value );
    }

    [Property, Title( "Health" ), Description( "Off shows the game's own health." ), Group( "HUD" ), Order( 21 )]
    public bool ShowHealth { get => IsOn( "hudhealth" ); set => Set( "hudhealth", value ); }

    [Property, Title( "Ammo" ), Description( "Off shows the game's own ammo." ), Group( "HUD" ), Order( 22 )]
    public bool ShowAmmo { get => IsOn( "hudammo" ); set => Set( "hudammo", value ); }

    [Property, Title( "Key hints" ), Description( "Which key reloads, sets up the bipod or goes to high ready." ), Group( "HUD" ), Order( 23 )]
    public bool ShowHints { get => IsOn( "hudhints" ); set => Set( "hudhints", value ); }

    [Property, Title( "Hitmarker" ), Group( "HUD" ), Order( 24 )]
    public bool ShowHitmarker { get => IsOn( "hitmarker" ); set => Set( "hitmarker", value ); }

    [Property, Title( "Right / left" ), Description( "Moves the gun on your screen. While aiming it is back in line with the sights." ), Group( "Gun on screen" ), Order( 30 ), Range( -2f, 2f ), Step( 0.1f )]
    public float GunRight { get => Offset( "gunright" ); set => SetOffset( "gunright", value ); }

    [Property, Title( "Up / down" ), Group( "Gun on screen" ), Order( 31 ), Range( -2f, 2f ), Step( 0.1f )]
    public float GunUp { get => Offset( "gunup" ); set => SetOffset( "gunup", value ); }

    [Property, Title( "Forward / back" ), Group( "Gun on screen" ), Order( 32 ), Range( -2f, 2f ), Step( 0.1f )]
    public float GunForward { get => Offset( "gunforward" ); set => SetOffset( "gunforward", value ); }

    [Property, Title( "Walking bob (x)" ), Description( "How much the gun moves while you walk, jump and land. Needs the game's view bobbing." ), Group( "Gun on screen" ), Order( 33 ), Range( 0f, 2f ), Step( 0.05f )]
    public float Bob { get => BobAmount(); set => Set( "bob", Math.Clamp( value, 0f, 2f ) ); }

    [Property, Title( "Look sway (x)" ), Description( "How much the gun trails behind when you look around. Needs the game's view bobbing." ), Group( "Gun on screen" ), Order( 34 ), Range( 0f, 2f ), Step( 0.05f )]
    public float Sway { get => SwayAmount(); set => Set( "sway", Math.Clamp( value, 0f, 2f ) ); }

    private static bool AimToggles() => Get( "toggleaim", 0f ) > 0.5f;
    public static bool TogglesSprint() => Get( "togglesprint", 0f ) > 0.5f;
    public static bool AutoReloads() => Get( "autoreload", 0f ) > 0.5f;

    public static bool HudShown() => IsOn( "hud" );

    /// <summary>Switches that start on.</summary>
    public static bool IsOn( string key ) => Get( key, 1f ) > 0.5f;

    public static float CrosshairScale() => Math.Clamp( Get( "crosshairsize", 1f ), 0.5f, 2f );
    public static float BobAmount() => Math.Clamp( Get( "bob", 1f ), 0f, 2f );
    public static float SwayAmount() => Math.Clamp( Get( "sway", 1f ), 0f, 2f );

    /// <summary>Forward, left, up.</summary>
    public static Vector3 GunOffset() => new( Offset( "gunforward" ), -Offset( "gunright" ), Offset( "gunup" ) );

    public static Color GetCrosshairColor()
    {
        var color = (CwCrosshairColor)(int)Get( "crosshaircolor", 0f );
        if ( color == CwCrosshairColor.Green ) return new Color( 0.3f, 1f, 0.35f, 1f );
        if ( color == CwCrosshairColor.Red ) return new Color( 1f, 0.25f, 0.2f, 1f );
        if ( color == CwCrosshairColor.Yellow ) return new Color( 1f, 0.9f, 0.2f, 1f );
        if ( color == CwCrosshairColor.Blue ) return new Color( 0.35f, 0.7f, 1f, 1f );
        return Color.White;
    }

    private static float Offset( string key ) => Math.Clamp( Get( key, 0f ), -2f, 2f );
    private static void SetOffset( string key, float value ) => Set( key, Math.Clamp( value, -2f, 2f ) );

    /// <summary>
    /// The whole look sensitivity for this weapon, or for no weapon. Assign it, never multiply it in: SCW assigns it
    /// while a weapon is out, and a gamemode may assign the same value all the time.
    /// </summary>
    public static float LookSensitivity( CwWeaponBase weapon )
    {
        float look = Get( "sensitivity", 1f );
        if ( !weapon.IsValid() ) return look;
        look *= weapon.ComputeEffectiveStats().MouseSens;
        if ( !weapon.IsAiming ) return look;

        float scope = weapon.LookScale;
        return look * (scope < 1f ? scope * Get( "scope", 1f ) : Get( "aim", 1f ));
    }

    /// <summary>Whether to aim, given whether the aim button is held.</summary>
    public static bool WantsAim( CwWeaponBase weapon, bool held )
    {
        if ( !AimToggles() ) return held;

        if ( State.AimWeapon != weapon || weapon.IsCwReloading || CwWeaponBase.Shared.MenuIsOpen )
        {
            State.AimWeapon = weapon;
            State.AimOn = false;
        }
        else if ( Input.Pressed( "attack2" ) && !CwBinds.TakesClick( "attack2" ) ) State.AimOn = !State.AimOn;

        return State.AimOn;
    }

    /// <summary>Lets go of toggle aim.</summary>
    public static void StopAim() => State.AimOn = false;

    /// <summary>The colour picked for this sight, else the general one from the settings.</summary>
    public static CwReticleColor ReticleFor( string sightId )
    {
        int value = (int)Get( $"reticle_{sightId}", Get( "reticle", 0f ) );
        return value >= 0 && value <= (int)CwReticleColor.Yellow ? (CwReticleColor)value : CwReticleColor.Red;
    }

    public static void SetReticle( string sightId, CwReticleColor color ) => Set( $"reticle_{sightId}", (int)color );

    public static int LaserFor( string laserId )
    {
        int value = (int)Get( $"laser_{laserId}", 1f );
        return value >= 0 && value < CwWeaponBase.LaserColors.Count ? value : 1;
    }

    public static void SetLaser( string laserId, int color ) => Set( $"laser_{laserId}", color );

    public static Color GetReticleColor( string sightId = null )
    {
        var color = ReticleFor( sightId );
        if ( color == CwReticleColor.Green ) return new Color( 0.15f, 1f, 0.2f, 1f );
        if ( color == CwReticleColor.Blue ) return new Color( 0.25f, 0.5f, 1f, 1f );
        if ( color == CwReticleColor.Yellow ) return new Color( 1f, 0.85f, 0.1f, 1f );
        return new Color( 1f, 0.1f, 0.08f, 1f );
    }

    public static float GetScopeResolution() => 256f * MathF.Pow( 2f, Get( "scopequality", 2f ) );

    private static float Get( string key, float fallback )
    {
        State.Values ??= CwDataFile.Load( FileName );
        return State.Values.TryGetValue( key, out var value ) ? value : fallback;
    }

    private static void Set( string key, bool on ) => Set( key, on ? 1f : 0f );

    private static void Set( string key, float value )
    {
        Get( key, value );
        State.Values[key] = value;
        FileSystem.Data.WriteJson( FileName, State.Values );
    }
}
