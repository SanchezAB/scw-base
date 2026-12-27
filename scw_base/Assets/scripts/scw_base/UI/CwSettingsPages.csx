using System;
using Sandbox.UI;

/// <summary>
/// What the server rules page edits. Changes go to the host, which checks the caller, so showing this to a player grants
/// nothing. It remembers its own edits so that a slider does not jump back while the host's answer is on its way.
/// </summary>
public sealed class CwServerRulesSheet
{
    private readonly Dictionary<string, float> _edited = new();

    [Property, Title( "Bullet damage (x)" ), Group( "Damage" ), Order( 0 ), Range( 0f, 5f ), Step( 0.05f )]
    public float DamageScale { get => Get( CwServerRules.Damage ); set => Set( CwServerRules.Damage, value ); }

    [Property, Title( "NPC bullet damage (x)" ), Description( "On top of Bullet damage. 1 means NPCs hurt as much as players do with the same gun." ), Group( "Damage" ), Order( 0 ), Range( 0f, 5f ), Step( 0.05f )]
    public float NpcDamageScale { get => Get( CwServerRules.NpcDamage ); set => Set( CwServerRules.NpcDamage, value ); }

    [Property, Title( "Headshots (x)" ), Description( "On top of each gun's own headshot bonus. 0 means headshots do no damage." ), Group( "Damage" ), Order( 1 ), Range( 0f, 5f ), Step( 0.05f )]
    public float HeadshotScale { get => Get( CwServerRules.Headshot ); set => Set( CwServerRules.Headshot, value ); }

    [Property, Title( "Knife damage (x)" ), Group( "Damage" ), Order( 2 ), Range( 0f, 5f ), Step( 0.05f )]
    public float KnifeScale { get => Get( CwServerRules.Knife ); set => Set( CwServerRules.Knife, value ); }

    [Property, Title( "Explosions (x)" ), Group( "Damage" ), Order( 3 ), Range( 0f, 5f ), Step( 0.05f )]
    public float ExplosionScale { get => Get( CwServerRules.Explosion ); set => Set( CwServerRules.Explosion, value ); }

    [Property, Title( "Bullets go through walls" ), Description( "Off stops every bullet at the first surface." ), Group( "Bullets" ), Order( 5 )]
    public bool AllowWalls { get => IsOn( CwServerRules.Walls ); set => Set( CwServerRules.Walls, value ? 1f : 0f ); }

    [Property, Title( "Bullets ricochet" ), Description( "Off stops bullets that hit a hard surface at a flat angle." ), Group( "Bullets" ), Order( 6 )]
    public bool AllowRicochet { get => IsOn( CwServerRules.Ricochet ); set => Set( CwServerRules.Ricochet, value ? 1f : 0f ); }

    [Property, Title( "Bullet speed (x)" ), Description( "Slower bullets take longer to arrive and drop more on the way. The damage stays the same." ), Group( "Bullets" ), Order( 7 ), Range( 0.25f, 3f ), Step( 0.05f )]
    public float BulletSpeedScale { get => Get( CwServerRules.BulletSpeed ); set => Set( CwServerRules.BulletSpeed, value ); }

    [Property, Title( "Bullet drop (x)" ), Description( "0 means bullets fly in a straight line." ), Group( "Bullets" ), Order( 8 ), Range( 0f, 3f ), Step( 0.05f )]
    public float BulletDropScale { get => Get( CwServerRules.BulletDrop ); set => Set( CwServerRules.BulletDrop, value ); }

    [Property, Title( "Suppression (x)" ), Description( "How much the edges of a player's screen blur and darken when bullets pass close by. 0 leaves only the sound." ), Group( "Bullets" ), Order( 8 ), Range( 0f, 1.5f ), Step( 0.05f )]
    public float SuppressionScale { get => Get( CwServerRules.Suppression ); set => Set( CwServerRules.Suppression, value ); }

    [Property, Title( "Recoil (x)" ), Description( "How far the aim climbs with each shot." ), Group( "Handling" ), Order( 9 ), Range( 0f, 3f ), Step( 0.05f )]
    public float RecoilScale { get => Get( CwServerRules.Recoil ); set => Set( CwServerRules.Recoil, value ); }

    [Property, Title( "Bullet spread (x)" ), Description( "Also shotgun pellets and the extra spread from moving. 0 means no spread at all." ), Group( "Handling" ), Order( 10 ), Range( 0f, 3f ), Step( 0.05f )]
    public float SpreadScale { get => Get( CwServerRules.Spread ); set => Set( CwServerRules.Spread, value ); }

    [Property, Title( "Aiming speed (x)" ), Description( "2 brings the sights up in half the time." ), Group( "Handling" ), Order( 11 ), Range( 0.25f, 3f ), Step( 0.05f )]
    public float AimSpeedScale { get => Get( CwServerRules.AimSpeed ); set => Set( CwServerRules.AimSpeed, value ); }

    [Property, Title( "Reload speed (x)" ), Description( "2 reloads in half the time." ), Group( "Handling" ), Order( 12 ), Range( 0.25f, 3f ), Step( 0.05f )]
    public float ReloadScale { get => Get( CwServerRules.Reload ); set => Set( CwServerRules.Reload, value ); }

    [Property, Title( "Slowdown (x)" ), Description( "How much heavy guns slow a player who sprints or walks while aiming. 0 means not at all." ), Group( "Handling" ), Order( 13 ), Range( 0f, 3f ), Step( 0.05f )]
    public float WeightScale { get => Get( CwServerRules.Weight ); set => Set( CwServerRules.Weight, value ); }

    [Property, Title( "Lower guns near walls" ), Description( "Up against a wall the gun is pulled back and cannot aim." ), Group( "Handling" ), Order( 14 )]
    public bool NearWalls { get => IsOn( CwServerRules.NearWalls ); set => Set( CwServerRules.NearWalls, value ? 1f : 0f ); }

    [Property, Title( "No shooting while sprinting" ), Description( "Guns are lowered and cannot fire or aim until a moment after the sprint. Knives and grenades still work." ), Group( "Handling" ), Order( 14 )]
    public bool SprintLowers { get => IsOn( CwServerRules.SprintLowers ); set => Set( CwServerRules.SprintLowers, value ? 1f : 0f ); }

    [Property, Title( "Spawn ammo (x)" ), Description( "Spare ammo guns come with, when they are first taken out. Never more than the maximum." ), Group( "Ammo" ), Order( 15 ), Range( 0f, 5f ), Step( 0.05f )]
    public float SpareScale { get => Get( CwServerRules.SpareAmmo ); set => Set( CwServerRules.SpareAmmo, value ); }

    [Property, Title( "Max ammo (x)" ), Description( "How much spare ammo guns can fill up to at ammo boxes. Rounds a gun already has stay." ), Group( "Ammo" ), Order( 16 ), Range( 0f, 5f ), Step( 0.05f )]
    public float MaxSpareScale { get => Get( CwServerRules.MaxSpareAmmo ); set => Set( CwServerRules.MaxSpareAmmo, value ); }

    [Property, Title( "Infinite spare ammo" ), Description( "For guns. Grenades and grenade launchers still run out." ), Group( "Ammo" ), Order( 17 )]
    public bool InfiniteReserve { get => IsOn( CwServerRules.InfiniteReserve ); set => Set( CwServerRules.InfiniteReserve, value ? 1f : 0f ); }

    [Property, Title( "Smoke time (x)" ), Group( "Grenades" ), Order( 18 ), Range( 0.5f, 4f ), Step( 0.05f )]
    public float SmokeScale { get => Get( CwServerRules.SmokeTime ); set => Set( CwServerRules.SmokeTime, value ); }

    [Property, Title( "Flash time (x)" ), Description( "How long flashbangs blind. 0 means not at all." ), Group( "Grenades" ), Order( 19 ), Range( 0f, 3f ), Step( 0.05f )]
    public float FlashScale { get => Get( CwServerRules.FlashTime ); set => Set( CwServerRules.FlashTime, value ); }

    [Property, Title( "Explosions make ears ring" ), Description( "Ringing and muffled sound for a second or two after an explosion close by." ), Group( "Grenades" ), Order( 19 )]
    public bool BlastRinging { get => IsOn( CwServerRules.BlastRinging ); set => Set( CwServerRules.BlastRinging, value ? 1f : 0f ); }

    [Property, Title( "Allow attachments" ), Group( "Equipment" ), Order( 20 )]
    public bool AllowAttachments { get => IsOn( CwServerRules.Attachments ); set => Set( CwServerRules.Attachments, value ? 1f : 0f ); }

    [Property, Title( "Allow grenade launchers" ), Group( "Equipment" ), Order( 21 )]
    public bool AllowLaunchers { get => IsOn( CwServerRules.Launchers ); set => Set( CwServerRules.Launchers, value ? 1f : 0f ); }

    [Property, Title( "Allow hand grenades" ), Group( "Equipment" ), Order( 22 )]
    public bool AllowGrenades { get => IsOn( CwServerRules.Grenades ); set => Set( CwServerRules.Grenades, value ? 1f : 0f ); }

    [Property, Title( "Only admins can take weapons and attachments from the SCW menu" ), Group( "Equipment" ), Order( 23 )]
    public bool AdminOnlyMenu { get => IsOn( CwServerRules.AdminOnlyMenu ); set => Set( CwServerRules.AdminOnlyMenu, value ? 1f : 0f ); }

    [Button( "Lock all attachments" ), Group( "Equipment" ), Order( 24 )]
    public void LockAll() => CwAttachmentLocks.RequestLock( "", true );

    [Button( "Unlock all attachments" ), Group( "Equipment" ), Order( 25 )]
    public void UnlockAll() => CwAttachmentLocks.RequestLock( "", false );

    public void ResetAll()
    {
        foreach ( var pair in CwServerRules.Rules ) _edited[pair.Key] = pair.Value.Default;
        CwServerRules.RequestReset();
        UnlockAll();
    }

    private float Get( string rule ) => _edited.TryGetValue( rule, out var value ) ? value : CwServerRules.Get( rule );
    private bool IsOn( string rule ) => Get( rule ) > 0.5f;

    private void Set( string rule, float value )
    {
        _edited[rule] = value;
        CwServerRules.RequestSet( rule, value );
    }
}

/// <summary>The same button at the bottom of each SCW page: one press puts the whole page back to its defaults.</summary>
public sealed class CwResetButton
{
    public static void AddTo( Panel page, string tooltip, Action reset )
    {
        page.StyleSheet.Load( "/scripts/scw_base/UI/cw_controls.scss" );
        page.AddClass( "cw-controls" );
        var button = page.AddChild<UIButton>( "cw-reset-all" );
        button.Text = "Reset";
        button.Tooltip = tooltip;
        button.AddEventListener( "onclick", reset );
    }
}

[Title( "Preferences" ), Group( "SCW" ), Icon( "tune" ), Order( -30 )]
public sealed class CwPreferencesPage : UtilityPage
{
    public CwPreferencesPage()
    {
        AddChild( new UISheet { Target = new CwPreferences(), PropertyFilter = UISheet.PropertiesAndButtons } ).Style.Width = Length.Percent( 100 );
        CwResetButton.AddTo( this, "Puts everything on this page back to its default", () => CwPreferences.ResetAll() );
    }
}

[Title( "Admin" ), Group( "SCW" ), Icon( "admin_panel_settings" ), Order( -29 )]
public sealed class CwServerRulesPage : UtilityPage
{
    public CwServerRulesPage()
    {
        CwServerRules.EnsureOnHost();
        var rules = new CwServerRulesSheet();
        AddChild( new UISheet { Target = rules, PropertyFilter = UISheet.PropertiesAndButtons } ).Style.Width = Length.Percent( 100 );
        CwResetButton.AddTo( this, "Puts every rule back to its default and unlocks all attachments", () => rules.ResetAll() );
    }

    public override bool IsPageVisible() => CwServerRules.IsAdmin( Connection.Local );
}
