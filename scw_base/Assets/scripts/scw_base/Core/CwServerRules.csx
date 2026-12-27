using System;

/// <summary>One server rule: its default, and the range the host accepts. Switches run from 0 to 1.</summary>
public sealed class CwRule
{
    public float Default { get; set; }
    public float Min { get; set; }
    public float Max { get; set; }
}

public sealed class CwServerRulesState
{
    public CwServerRules Instance;
    /// <summary>Lets a gamemode add its own admins to Sandbox's. Asked on the host, and on clients to show the page.</summary>
    public Func<Connection, bool> ExternalAdminCheck;
}

/// <summary>
/// What SCW does on this server. The host owns the values, saves them to <c>scw_server.json</c> in its data folder,
/// and the engine sends them to every player, including those who join later. In a single-player game you are the host.
/// </summary>
public sealed class CwServerRules : Component
{
    private const string FileName = "scw_server.json";

    public const string Damage = "damage";
    public const string NpcDamage = "npcdamage";
    public const string Headshot = "headshot";
    public const string Explosion = "explosion";
    public const string Recoil = "recoil";
    public const string Spread = "spread";
    public const string InfiniteReserve = "infinitereserve";
    public const string Attachments = "attachments";
    public const string Launchers = "launchers";
    public const string Grenades = "grenades";
    public const string AdminOnlyMenu = "adminonlymenu";
    public const string Knife = "knife";
    public const string Walls = "walls";
    public const string Ricochet = "ricochet";
    public const string Reload = "reload";
    public const string AimSpeed = "aimspeed";
    public const string BulletSpeed = "bulletspeed";
    public const string BulletDrop = "bulletdrop";
    public const string Weight = "weight";
    public const string NearWalls = "nearwalls";
    public const string SpareAmmo = "spareammo";
    public const string MaxSpareAmmo = "maxspareammo";
    public const string SmokeTime = "smoketime";
    public const string FlashTime = "flashtime";
    public const string Suppression = "suppression";
    public const string BlastRinging = "blastringing";
    public const string SprintLowers = "sprintlowers";

    public static readonly CwServerRulesState Shared = new();

    public static readonly Dictionary<string, CwRule> Rules = new()
    {
        [Damage] = new CwRule { Default = 1f, Max = 5f },
        [NpcDamage] = new CwRule { Default = 0.35f, Max = 5f },
        [Headshot] = new CwRule { Default = 1f, Max = 5f },
        [Explosion] = new CwRule { Default = 1f, Max = 5f },
        [Recoil] = new CwRule { Default = 1f, Max = 3f },
        [Spread] = new CwRule { Default = 1f, Max = 3f },
        [InfiniteReserve] = new CwRule { Default = 0f, Max = 1f },
        [Attachments] = new CwRule { Default = 1f, Max = 1f },
        [Launchers] = new CwRule { Default = 1f, Max = 1f },
        [Grenades] = new CwRule { Default = 1f, Max = 1f },
        [AdminOnlyMenu] = new CwRule { Default = 0f, Max = 1f },
        [Knife] = new CwRule { Default = 1f, Max = 5f },
        [Walls] = new CwRule { Default = 1f, Max = 1f },
        [Ricochet] = new CwRule { Default = 1f, Max = 1f },
        [Reload] = new CwRule { Default = 1f, Min = 0.25f, Max = 3f },
        [AimSpeed] = new CwRule { Default = 1f, Min = 0.25f, Max = 3f },
        [BulletSpeed] = new CwRule { Default = 1f, Min = 0.25f, Max = 3f },
        [BulletDrop] = new CwRule { Default = 1f, Max = 3f },
        [Weight] = new CwRule { Default = 1f, Max = 3f },
        [NearWalls] = new CwRule { Default = 1f, Max = 1f },
        [SpareAmmo] = new CwRule { Default = 1f, Max = 5f },
        [MaxSpareAmmo] = new CwRule { Default = 1f, Max = 5f },
        // Below this a cloud is gone before it has built up
        [SmokeTime] = new CwRule { Default = 1f, Min = 0.5f, Max = 4f },
        [FlashTime] = new CwRule { Default = 1f, Max = 3f },
        [Suppression] = new CwRule { Default = 1f, Max = 1.5f },
        [BlastRinging] = new CwRule { Default = 1f, Max = 1f },
        [SprintLowers] = new CwRule { Default = 1f, Max = 1f },
    };

    /// <summary>Only rules that were changed from their default.</summary>
    [Sync( SyncFlags.FromHost )]
    public NetDictionary<string, float> Values { get; set; } = new();

    protected override void OnAwake() => Shared.Instance = this;

    public static float Get( string rule )
    {
        var instance = Shared.Instance;
        if ( instance.IsValid() && instance.Values != null && instance.Values.TryGetValue( rule, out var value ) ) return value;
        return Rules[rule].Default;
    }

    public static bool IsOn( string rule ) => Get( rule ) > 0.5f;

    public static bool IsAdmin( Connection connection )
    {
        if ( connection == null ) return false;
        if ( Permissions.Has( connection, "admin" ) ) return true;
        return Shared.ExternalAdminCheck != null && Shared.ExternalAdminCheck( connection );
    }

    // --- Changing them ---

    [Rpc.Host]
    public static void RequestSet( string rule, float value )
    {
        if ( !IsAdmin( Rpc.Caller ?? Connection.Local ) ) return;
        if ( rule == null || !Rules.TryGetValue( rule, out var limits ) || !float.IsFinite( value ) ) return;

        EnsureOnHost();
        Shared.Instance.Values[rule] = Math.Clamp( value, limits.Min, limits.Max );
        Save();
    }

    [Rpc.Host]
    public static void RequestReset()
    {
        if ( !IsAdmin( Rpc.Caller ?? Connection.Local ) ) return;

        EnsureOnHost();
        Shared.Instance.Values.Clear();
        Save();
    }

    private static void Save()
    {
        var saved = new Dictionary<string, float>();
        foreach ( var pair in Shared.Instance.Values ) saved[pair.Key] = pair.Value;
        FileSystem.Data.WriteJson( FileName, saved );
    }

    /// <summary>Host: puts the rules in the scene the first time they are needed.</summary>
    public static void EnsureOnHost()
    {
        if ( !Networking.IsHost || Shared.Instance.IsValid() ) return;

        var go = new GameObject( true, "cw_server_rules" );
        go.Flags |= GameObjectFlags.NotSaved;
        var rules = go.Components.Create<CwServerRules>();
        go.Components.Create<CwSpawnGate>();
        go.Components.Create<CwHitCheck>();
        go.Components.Create<CwAttachmentLocks>().Load();
        foreach ( var pair in CwDataFile.Load( FileName ) )
            if ( Rules.TryGetValue( pair.Key, out var limits ) )
                rules.Values[pair.Key] = Math.Clamp( pair.Value, limits.Min, limits.Max );
        go.NetworkSpawn();
    }

    // --- Applying them ---

    /// <summary>Every machine runs this, because the shooter's own machine works out bullet damage.</summary>
    public static void Apply( CwEffectiveStats stats, CwWeaponConfig cfg )
    {
        // A grenade's damage is scaled by the Explosion rule when it goes off.
        if ( !cfg.IsProjectile ) stats.Damage *= Get( Damage );
        stats.HeadshotMult *= Get( Headshot );
        stats.RecoilPitch *= Get( Recoil );
        stats.RecoilYaw *= Get( Recoil );
        stats.SpreadHip *= Get( Spread );
        stats.SpreadAim *= Get( Spread );
        stats.SpreadPerShot *= Get( Spread );
        stats.MaxSpreadInc *= Get( Spread );
        stats.PelletSpread *= Get( Spread );
        stats.MoveSpread *= Get( Spread );
        stats.RecoilRule = Get( Recoil );
        stats.MuzzleVelocity *= Get( BulletSpeed );
        stats.AimSpeed *= Get( AimSpeed );
        stats.ReloadSpeed *= Get( Reload );
        stats.ReloadTac /= Get( Reload );
        stats.ReloadEmpty /= Get( Reload );
        stats.SpeedDec *= Get( Weight );
    }

    /// <summary>The most spare rounds a gun may hold with this magazine. Grenades are counted one by one and have no rule.</summary>
    public static int SpareLimit( CwWeaponConfig cfg, int magazine )
        => (int)MathF.Round( cfg.MaxReserveMagazines * magazine * (cfg.IsProjectile ? 1f : Get( MaxSpareAmmo )) );

    public static int SpareAtSpawn( CwWeaponConfig cfg )
        => Math.Min( (int)MathF.Round( cfg.StartingReserveAmmo * (cfg.IsProjectile ? 1f : Get( SpareAmmo )) ), SpareLimit( cfg, cfg.MagazineSize ) );

    public static bool AllowsAttachment( CwAttachmentConfig att )
        => IsOn( Attachments ) && (!att.IsGrenadeLauncher || IsOn( Launchers ));

    /// <summary>Host: takes off attachments that are no longer allowed.</summary>
    public static void EnforceOnHost( CwWeaponBase weapon )
    {
        if ( !Networking.IsHost ) return;
        EnsureOnHost();

        int before = weapon.EquippedAttachments.Count;
        if ( before == 0 || weapon.Config is not { } cfg ) return;
        weapon.TakeOff( id => !weapon.HasRequired( cfg, id ) );
        weapon.TakeOff( id => CwRegistry.GetAttachment( id ) is { } att && (!AllowsAttachment( att ) || !CwAttachmentLocks.AllowsOn( weapon, id )) );
        if ( weapon.EquippedAttachments.Count < before ) weapon.FitMagazine();
    }

    public static bool CanUseMenu( Connection connection ) => !IsOn( AdminOnlyMenu ) || IsAdmin( connection );

    public static bool CanTakeFromMenu( Connection connection, CwWeaponBase weapon )
    {
        if ( !CanUseMenu( connection ) ) return false;
        return IsOn( Grenades ) || weapon.Config == null || !weapon.Config.IsProjectile;
    }
}
