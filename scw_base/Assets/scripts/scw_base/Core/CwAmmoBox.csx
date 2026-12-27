/// <summary>What the last box did on this machine, for its panel and the ammo tag.</summary>
public sealed class CwAmmoBoxState
{
    public float GaveAt = -100f;
    public int Rounds;
    public CwAmmoBox From;
    // The attachment picked up last
    public string TookId;
    public Vector3 TookFrom;
    public float TookAt = -100f;
}

/// <summary>
/// An ammunition box. Press Use on it to get one magazine for the gun in your hands, up to that gun's
/// <see cref="CwWeaponConfig.MaxReserveMagazines"/>. An empty <see cref="AmmoType"/> feeds any gun and any grenade;
/// <see cref="Grenades"/> feeds only hand and launcher grenades, one per press.
/// </summary>
public sealed class CwAmmoBox : Component, Component.IPressable
{
    public const float Reach = 160f;
    public const string Grenades = "grenade";

    public static readonly CwAmmoBoxState Shared = new();

    // Sandbox's own file; it has one for rifle and pistol rounds alike
    const string PickupSound = "sounds/weapons/ammo_pickup.sound";
    // Its length. Scripts have no ResourceLibrary to read it from.
    const float PickupSeconds = 0.71f;
    // Host: when each player's last pickup stops sounding, across all boxes
    static readonly Dictionary<Guid, float> _busyUntil = new();

    [Property, Sync( SyncFlags.FromHost )] public string AmmoType { get; set; } = "";

    /// <summary>Magazines left. Below zero never runs out.</summary>
    [Property, Sync( SyncFlags.FromHost )] public int Magazines { get; set; } = 5;

    protected override void OnStart()
    {
        CwAmmoBoxHud.Ensure( Scene );
        if ( !string.IsNullOrEmpty( AmmoType ) && AmmoType != Grenades && CwRegistry.GetAmmo( AmmoType ) == null )
            CwRegistry.Warn( $"ammo box \"{GameObject.Name}\" has AmmoType \"{AmmoType}\", which is not registered. No gun can use it." );
    }

    /// <summary>Rounds this box would hand a gun that already has <paramref name="reserve"/> spare. Zero: it can't take ammo.</summary>
    public int RoundsFor( CwWeaponBase gun, int reserve, bool launcher )
    {
        var cfg = gun?.Config;
        if ( Magazines == 0 || cfg == null ) return 0;
        bool grenade = cfg.IsProjectile || launcher;
        if ( !string.IsNullOrEmpty( AmmoType ) && AmmoType != (grenade ? Grenades : cfg.AmmoType) ) return 0;
        if ( launcher ) return gun.LauncherGrenades < CwWeaponBase.MaxLauncherGrenades ? 1 : 0;
        // Never more spares than the soldier starts with
        if ( cfg.IsProjectile ) return reserve < cfg.StartingReserveAmmo ? 1 : 0;

        int magazine = gun.ComputeEffectiveStats().MagSize;
        return Math.Clamp( CwServerRules.SpareLimit( cfg, magazine ) - Math.Max( 0, reserve ), 0, magazine );
    }

    public bool CanPress( Component.IPressable.Event e ) => Magazines != 0;

    public bool Press( Component.IPressable.Event e )
    {
        var gun = CwWeaponBase.Shared.LocalActiveWeapon;
        if ( gun.IsValid() ) Take( gun.LauncherActive );
        return true;
    }

    [Rpc.Host]
    private void Take( bool launcher )
    {
        var caller = Rpc.Caller;
        var player = Player.FindForConnection( caller );
        if ( player == null || player.WorldPosition.Distance( WorldPosition ) > Reach ) return;

        // Time restarts with each session, so a wait longer than the sound is a stale one
        if ( _busyUntil.TryGetValue( caller.Id, out var until ) && Time.Now < until && until - Time.Now < PickupSeconds + 0.1f ) return;

        var gun = player.GameObject.Components.GetAll<CwWeaponBase>( FindMode.EverythingInSelfAndDescendants )
            .FirstOrDefault( g => g.GameObject.Enabled );
        int rounds = RoundsFor( gun, gun?.ReserveAmmo ?? 0, launcher );
        if ( rounds <= 0 ) return;
        _busyUntil[caller.Id] = Time.Now + PickupSeconds;

        if ( launcher ) gun.LauncherGrenades += rounds;
        else gun.GiveReserve( rounds );
        if ( Magazines > 0 ) Magazines--;
        using ( Rpc.FilterInclude( caller ) ) Gave( rounds );

        if ( Magazines == 0 ) GameObject.Destroy();
    }

    [Rpc.Broadcast]
    private void Gave( int rounds )
    {
        if ( Rpc.Caller != null && !Rpc.Caller.IsHost ) return;
        Shared.GaveAt = Time.Now;
        Shared.Rounds = rounds;
        Shared.From = this;
        // On its own it would play at the middle of the map
        var gun = CwWeaponBase.Shared.LocalActiveWeapon;
        if ( gun.IsValid() ) gun.PlayHeld( PickupSound );
    }
}
