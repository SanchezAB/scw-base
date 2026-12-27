using System;

/// <summary>
/// The base of every SCW weapon, on Sandbox's own <see cref="IronSightsWeapon"/>: firing, reloading, recoil, spread,
/// stance, attachments and where the first-person gun is held. Guns build on <see cref="CwPosedWeapon"/>.
/// </summary>
public class CwWeaponBase : IronSightsWeapon, Global.IPlayerEvents
{
    // CW 2.0's M203: reload time, blast and launch speed
    private const float LauncherReloadSeconds = 2.6f;
    private const float LauncherDamage = 100f;
    private const float LauncherRadius = 800f;
    public const float LauncherSpeed = 2996f;
    public const int MaxLauncherGrenades = 5;
    private const float SmokeRoundRadius = 384f;
    private const string SmokeRoundSound = "scw/sounds/smoke_pop.sound";
    private const string PinPullSoundPath = "scw/sounds/pinpull.sound";
    private const float QuickSwapSeconds = 0.2f;

    /// <summary>The trigger and reload key work the underbarrel launcher instead of the gun.</summary>
    public bool LauncherActive { get; private set; }
    /// <summary>Grenades left, the loaded one included. The host counts them.</summary>
    [Sync( SyncFlags.FromHost )]
    public int LauncherGrenades { get; set; } = MaxLauncherGrenades;
    /// <summary>What the launcher fires next. All kinds come out of the same grenades.</summary>
    [Sync( SyncFlags.FromHost )]
    public CwLauncherRound LauncherRound { get; set; }
    int _launches;
    // The quick grenade: when it began (0 for none), how far it is, and the grenade shown in place of the gun
    float _quickAt;
    int _quickStep;
    CwWeaponBase _quickFrag;
    GameObject _quickVm;
    readonly List<GameObject> _quickHidden = new();
    float _quickDone;
    float _hostNextQuick;
    public bool LauncherLoaded => _launcherLoaded && LauncherGrenades > 0;

    private const float WallClearanceDistance = 32f;
    /// <summary>The most, in degrees, that the view swings up and back again.</summary>
    private const float MaxPunch = 2.5f;
    /// <summary>From this magnification on, scope sensitivity replaces aiming sensitivity.</summary>
    private const float ScopeSensitivityZoom = 3f;
    // CW 2.0's bipod: seconds to move it, and how far you can turn on it
    private const float BipodSeconds = 0.25f;
    private const float BipodYaw = 30f;
    private const float BipodPitch = 10f;
    // CW 2.0's high ready pose, from the aimed position
    private static readonly Vector3 HighReadyOffset = new( 6f, -0.7f, -2.5f );
    private static readonly Vector3 HighReadyPistolOffset = new( 1.5f, -0.7f, -2f );
    private const string AttachSoundPath = "scw/sounds/attach.sound";
    private const string DetachSoundPath = "scw/sounds/detach.sound";
    private const string SelectorSoundPath = "scw/sounds/selector.sound";
    private const string SightRaiseSoundPath = "scw/sounds/sightraise1.sound";
    private const string SightLowerSoundPath = "scw/sounds/sightlower1.sound";
    private const string SwitchSoundPath = "scw/sounds/switch1.sound";
    private const string DryFireSoundPath = "scw/sounds/dry_fire.sound";
    private const string HolsterSoundPath = "scw/sounds/holster.sound";

    public static readonly CwSharedState Shared = new();

    // --- Networked state ---

    [Property, Sync( SyncFlags.FromHost )]
    public string ConfigId { get; set; } = "";

    [Sync( SyncFlags.FromHost )]
    public CwFireMode ActiveFireMode { get; set; } = CwFireMode.Semi;

    [Sync( SyncFlags.FromHost )]
    public NetList<string> EquippedAttachments { get; set; } = new();

    [Sync( SyncFlags.FromHost )]
    public bool LaserOn { get; set; } = true;

    /// <summary>Index into <see cref="LaserColors"/>.</summary>
    [Sync( SyncFlags.FromHost )]
    public int LaserColor { get; set; } = 1;

    // CW 2.0's laser colours, more saturated
    public static readonly List<CwLaserColor> LaserColors = new()
    {
        new() { Name = "Red", Color = new Color( 1f, 0.08f, 0.06f, 1f ) },
        new() { Name = "Green", Color = new Color( 0.12f, 1f, 0.2f, 1f ) },
        new() { Name = "Blue", Color = new Color( 0.2f, 0.35f, 1f, 1f ) },
        new() { Name = "Yellow", Color = new Color( 1f, 0.85f, 0.05f, 1f ) },
    };

    // First-person optic, for CwOpticView
    protected GameObject VmGunFrame { get; private set; }
    protected GameObject VmOptic { get; private set; }
    /// <summary>The mounted underbarrel launcher in first person. It has its own left arm and animations.</summary>
    protected SkinnedModelRenderer VmLauncher { get; private set; }
    protected CwAttachmentConfig VmOpticConfig { get; private set; }

    // --- Runtime state ---

    // The holder's machine and the host both count these. The host's count is the real one; the holder's runs ahead of it
    // so shooting and reloading never wait for an answer, and RpcAmmo puts it right when the two disagree.
    public int ShotsInMagazine { get; set; }
    public int ReserveAmmo { get; private set; }
    public bool HasChamberedRound { get; private set; }
    /// <summary>Counts this gun's shots and reloads: on the holder's machine the last one done, on the host the last one heard of.</summary>
    public int AmmoAction { get; private set; }
    public float CurrentSpreadDegrees { get; private set; }
    public bool IsCwReloading => _shellStage != CwShellStage.None || Time.Now < _launcherReloadUntil || (_reloadFinishTime > 0f && Time.Now < _reloadFinishTime);

    /// <summary>Drawing, reloading or moving the bipod: no shooting, aiming or reloading until the animation is done.</summary>
    public bool IsBusy => _quickAt > 0f || IsCwReloading || Time.Now < _busyUntil || (!_wasDeployed && ViewModel.IsValid());

    protected virtual CwWeaponConfig DefaultConfig => null;

    // The registry goes first, so that an addon can replace another's config
    public CwWeaponConfig Config => CwRegistry.GetWeapon( string.IsNullOrEmpty( ConfigId ) ? DefaultConfig?.Id : ConfigId ) ?? DefaultConfig;

    protected override Vector3 ViewModelOffset => _computedViewModelOffset;

    // Sandbox asks the held weapon what to hide. Its IHudEvents never reaches a script, so CwHud cannot.
    public override bool WantsHideHud => true;
    public override HudElement HiddenHudElements
    {
        get
        {
            // SCW draws its own crosshair whether or not the rest of its HUD is on
            var hidden = HudElement.Crosshair;
            if ( !CwPreferences.HudShown() ) return hidden;
            if ( CwPreferences.IsOn( "hudammo" ) ) hidden |= HudElement.Ammo;
            return CwHud.Shared.HealthSource == null && CwPreferences.IsOn( "hudhealth" ) ? hidden | HudElement.Vitals : hidden;
        }
    }

    Vector3 _computedViewModelOffset;
    float _lastShotTime = float.NegativeInfinity;
    float _spreadIncrease;
    float _reloadStartTime;
    float _reloadFinishTime;
    bool _reloadIsEmpty;
    CwShellStage _shellStage;
    bool _launcherLoaded = true;
    float _launcherReloadUntil;
    float _hostNextLaunch;
    float _shellNextTime;
    bool _shellStop;
    bool _shellLoaded;
    int _reloadSoundStage;
    List<CwTimedSound> _animSounds;
    int _animSoundIndex;
    float _animSoundStart;
    float _animSoundSpeed = 1f;
    bool _burstActive;
    int _burstRemaining;
    bool _wasAiming;
    bool _wasDeployed;
    bool _grenadePendingThrow;
    bool _switchingLauncher;
    float _grenadeThrowAt;
    int _casings;
    float _casingsAt;
    bool _casingsDrop;
    bool _launcherCasing;

    Vector3 _wallPullbackOffset;
    bool _wallTooClose;
    // CW 2.0's viewmodel kick: the trail chases the kick, and the kick heads for what the trail has not caught up with
    Vector3 _recoilKickPos;
    Angles _recoilKickAng;
    Vector3 _recoilTrailPos;
    Angles _recoilTrailAng;
    float _recoilRestoreSpeed;
    float _kickIntensity;
    float _kickLowerSpeed;
    // Source's view punch, in degrees and degrees per second
    float _punch;
    float _punchVelocity;
    Vector3 _boltOffset;
    Vector3? _muzzleInView;
    Transform? _boltRest;
    float _busyUntil;
    float _burstReadyAt;
    int _shotsFired;
    float _hostShotBudget = 3f;
    float _hostLastShot;
    // Host: the reload a remote holder says they started, 0 for none
    float _hostReloadAt;
    bool _hostReloadEmpty;
    float _hostNextShell;
    bool _ammoReady;
    // Holder: the action number of the last reload
    int _lastLoad;
    float _readyBlend;
    float _bipodBlend;
    ModelRenderer _vmBipod;
    /// <summary>The bipod's feet seen from the eye, with the gun at the hip.</summary>
    Vector3 _bipodFeet = new( 24f, -4f, -14f );
    /// <summary>Where they stand in the world.</summary>
    Vector3 _bipodStand;
    Vector3 _deployEye;
    Angles _deployAngles;
    float _zoom;
    string _zoomFor = "";
    float _customizeBlend;
    float _sprintBlend;
    bool _sprinting;
    float _raisedAt;
    GameObject _bobRestFor;
    Vector3 _bobRest;

    string _lastVmAttachmentSig = "";
    string _lastWmAttachmentSig = "";
    readonly List<GameObject> _vmAttachments = new();
    readonly List<GameObject> _wmAttachments = new();
    GameObject _vmMuzzleAnchor;
    readonly CwWeaponLights _lights = new();
    ModelRenderer _vmLaser;
    ModelRenderer _wmLaser;
    GameObject _wmGunFrame;
    GameObject _lastVmInstance;

    // The camera's own near plane while this gun changes it, 0 while it does not
    float _cameraNear;
    readonly CwRateLimit _shotLimit = new();
    readonly CwRateLimit _launchLimit = new();
    readonly CwRateLimit _gestureLimit = new();
    readonly CwRateLimit _claimLimit = new();

    /// <summary>The preset this player put on last, null after taking it off. Only on their own machine.</summary>
    public string ActivePreset { get; set; }

    // One for all guns
    static readonly CwMovement Movement = new();

    protected override void OnAwake()
    {
        base.OnAwake();

        var def = DefaultConfig;
        if ( def != null )
        {
            if ( CwRegistry.GetWeapon( def.Id ) == null ) CwRegistry.RegisterWeapon( def );
            if ( string.IsNullOrEmpty( ConfigId ) )
                ConfigId = def.Id;
        }
    }

    // Not in OnAwake: a gun that goes straight into the inventory only wakes when it is first drawn
    protected override bool OnAdding( BaseInventoryComponent inventory )
    {
        // the inventory counts slots from 0
        if ( Config is { } cfg ) PreferredSlot = cfg.Slot - 1;
        CwServerRules.EnsureOnHost();
        return base.OnAdding( inventory );
    }

    protected override void OnStart()
    {
        base.OnStart();

        var cfg = Config;
        if ( cfg == null || (!string.IsNullOrEmpty( ConfigId ) && CwRegistry.GetWeapon( ConfigId ) == null) )
            CwRegistry.Warn( $"\"{GameObject.Name}\" has ConfigId \"{ConfigId}\", which is not registered. {(cfg == null ? "It does not work." : $"It uses \"{cfg.Id}\" instead.")}" );
        if ( cfg == null ) return;
        CwRegistry.Check( cfg );

        InitAmmo();

        if ( Networking.IsHost && cfg.FireModes.Count > 0 ) ActiveFireMode = cfg.FireModes[0];
        // The holder may have asked before this gun woke up here
        SendAmmo();
    }

    public void InitAmmo()
    {
        var cfg = Config;
        if ( _ammoReady || cfg == null ) return;
        ShotsInMagazine = cfg.MagazineSize;
        HasChamberedRound = cfg.Chamberable;
        CwServerRules.EnsureOnHost();
        ReserveAmmo = CwServerRules.SpareAtSpawn( cfg );
        _ammoReady = true;
    }

    protected override void OnUpdate()
    {
        base.OnUpdate();
        CwServerRules.EnforceOnHost( this );
        SyncDroppedModel();
        // CW 2.0 lets the arms swing with a pistol. The body has no lowered pose for long guns that works while moving.
        if ( IsPistol && HoldType is "pistol" or "none" ) HoldType = GunIsLowered ? "none" : "pistol";
        if ( Networking.IsHost && Config != null ) HostSpeedDec = ComputeEffectiveStats().SpeedDec;

        if ( IsMine && IsActive )
            Shared.LocalActiveWeapon = this;
        else if ( Shared.LocalActiveWeapon == this && !IsActive )
            Shared.LocalActiveWeapon = null;

        if ( !IsActive )
        {
            _burstActive = false;
            _wallPullbackOffset = Vector3.Zero;
            _wasDeployed = false;
            _lights.Clear();
            return;
        }

        // Just drawn, or Sandbox made a new view model
        if ( !IsProxy && ViewModel.IsValid() && (!_wasDeployed || ViewModel != _lastVmInstance) )
        {
            _wasDeployed = true;
            _lastVmInstance = ViewModel;
            OnCwDeployed();
        }

        UpdateSprint();
        UpdateEffectiveAimState();
        ApplyLookSensitivity( CwPreferences.LookSensitivity( this ) );
        if ( !IsProxy && Owner?.Controller is { } controller )
        {
            _movesHolder = true;
            Movement.ApplyWeight( controller, HostSpeedDec, IsAiming );
            Movement.ApplySprint( controller );
        }
        KeepReserveFull();
        MirrorAmmo();
        UpdateBlendsAndRecoil();
        UpdateViewModelSequenceIdleReturn();
        SyncVisualAttachments();
        UpdateBurst();
        UpdatePendingGrenadeThrow();
        UpdateReloadTimer();
        UpdateQuickGrenade();
        UpdateShellReload();
        UpdateAnimSounds();
        UpdateSpreadRecovery();
        UpdateWallClearance();
    }

    void RestoreCamera()
    {
        if ( _cameraNear > 0f && Scene?.Camera != null ) Scene.Camera.ZNear = _cameraNear;
        _cameraNear = 0f;
    }

    protected override void OnHolstered()
    {
        base.OnHolstered();
        RestoreCamera();
        if ( _wasDeployed && !IsProxy && Owner.IsValid() ) PlayHeld( HolsterSoundPath );
        ApplyLookSensitivity( 1f );
        RestoreMovement();
        _burstActive = false;
        _reloadFinishTime = 0f;
        _hostReloadAt = 0f;
        _shellStage = CwShellStage.None;
        LauncherActive = false;
        BipodDeployed = false;
        _bipodBlend = 0f;
        _readyBlend = 0f;
        _punch = 0f;
        _punchVelocity = 0f;
        _recoilTrailPos = Vector3.Zero;
        _recoilTrailAng = Angles.Zero;
        _boltOffset = Vector3.Zero;
        _animSounds = null;
        _grenadePendingThrow = false;
        _wallPullbackOffset = Vector3.Zero;
        EndQuickGrenade();
        _quickDone = 0f;
        _recoilKickPos = Vector3.Zero;
        _recoilKickAng = Angles.Zero;
        _customizeBlend = 0f;
        _sprintBlend = 0f;
        _sprinting = false;
        _raisedAt = 0f;
        if ( !IsProxy ) GunIsLowered = false;
        _wasDeployed = false;
        _wasAiming = false;
        ClearVmAttachments();
        ClearWmAttachments();
        _lights.Clear();

        if ( Shared.LocalActiveWeapon == this )
        {
            Shared.LocalActiveWeapon = null;
            if ( Shared.MenuIsOpen )
                CwCustomizationMenu.Close();
        }
    }

    protected override void OnDestroy()
    {
        if ( IsActive ) RestoreMovement();
        RestoreCamera();
        ClearVmAttachments();
        ClearWmAttachments();
        _lights.Clear();
        base.OnDestroy();
    }

    void OnCwDeployed()
    {
        var cfg = Config;
        if ( cfg == null ) return;

        // It may have been someone else's gun until now
        RpcAskAmmo( AmmoAction );

        if ( !string.IsNullOrEmpty( cfg.AnimDraw ) )
        {
            PlayViewModelAnim( cfg.AnimDraw, looping: false, ComputeEffectiveStats().DrawSpeed );
            _busyUntil = Time.Now + ViewModelAnimSeconds();
        }
        else PlayViewModelAnim( cfg.AnimIdle, looping: true );

        if ( _animSounds == null ) PlayHeld( cfg.DrawSound );

        _lastVmAttachmentSig = "";
        SyncVisualAttachments();
    }

    /// <summary>The HUD shows the ammo.</summary>
    public bool IsCheckingAmmo => CwBinds.Down( CwBinds.CheckAmmo );

    protected override bool WantsReload() => CwBinds.Pressed( CwBinds.Reload );

    // Reload() itself does nothing without spare ammo, or while the gun is being drawn or reloaded
    bool WantsAutoReload()
    {
        var cfg = Config;
        if ( cfg == null || cfg.IsProjectile || !CwPreferences.AutoReloads() || HasAnyAmmo ) return false;
        // This runs before the update that puts the rounds in, so a reload that is just done is not a new one
        if ( _reloadFinishTime > 0f || LauncherActive || Shared.MenuIsOpen || _wallTooClose || _sprintBlend > 0.1f ) return false;
        // The last shot plays out first, or a pump gun would never eject its last case
        return Time.Now - _lastShotTime > MathF.Max( 0.3f, ComputeEffectiveStats().ShotSeconds );
    }

    /// <summary>Where on screen (0 to 1) the HUD tag hangs from the first-person gun; null without one.</summary>
    public Vector2? TagAnchor { get; private set; }

    protected override void OnControl()
    {
        base.OnControl();

        if ( IsProxy || !IsActive ) return;

        CwHud.Ensure( Scene );
        ApplyLaserColor();

        IsAiming = CwPreferences.WantsAim( this, IsAiming );

        var launcher = GetLauncher();
        if ( launcher == null ) LauncherActive = false;
        else
        {
            if ( !Shared.MenuIsOpen && CwBinds.Pressed( CwBinds.Launcher ) )
            {
                _switchingLauncher = true;
                CwPreferences.StopAim();
                if ( !IsBusy )
                {
                    LauncherActive = !LauncherActive;
                    _burstActive = false;
                    PlayLauncherAnim( LauncherActive ? "idle2fire" : "idle" );
                    PlayHeld( SelectorSoundPath );
                }
            }
        }
        if ( CwBinds.TakesClick( "attack2" ) )
        {
            CwPreferences.StopAim();
            IsAiming = false;
        }
        // Wait for the other button before aiming, or the sights start to come up on the way to the launcher
        if ( CwBinds.MayCombine( "attack2" ) ) IsAiming = false;
        // The click that switches never aims, however long it is held
        if ( _switchingLauncher ) IsAiming = false;
        if ( !Input.Down( "attack2" ) ) _switchingLauncher = false;

        var cfg = Config;
        if ( SprintBlocks ) CwPreferences.StopAim();
        if ( Shared.MenuIsOpen || IsBusy || _wallTooClose || SprintBlocks || cfg is { IsProjectile: true } ) IsAiming = false;
        if ( !Shared.MenuIsOpen && CwBinds.Pressed( CwBinds.QuickGrenade ) ) StartQuickGrenade();

        if ( IsAiming != _wasAiming )
        {
            _wasAiming = IsAiming;
            // a knife's right click is a stab, not aiming
            if ( cfg != null && !cfg.IsProjectile && cfg.Category != "Melee" )
                PlayHeld( IsAiming ? SightRaiseSoundPath : SightLowerSoundPath );
        }

        UpdateStance();
        UpdateScopeZoom();

        if ( WantsReload() || WantsAutoReload() ) Reload();
        if ( CwBinds.Pressed( CwBinds.FireMode ) )
        {
            PlayHeld( SelectorSoundPath );
            RpcCycleFireMode();
        }
        if ( CwBinds.Pressed( CwBinds.Menu ) ) ToggleCustomizationMenu();
        if ( Shared.MenuIsOpen ) return;
        if ( Input.Pressed( "attack1" ) && IsDryFire() ) PlayHeld( DryFireSoundPath );
        if ( CwBinds.Pressed( CwBinds.Laser ) && ComputeEffectiveStats().HasLaser )
        {
            PlayHeld( SwitchSoundPath );
            RpcToggleLaser();
        }
    }

    // --- Native Sandbox ViewModel placement (Hip / ADS / Sprint / Sideways Customize / Recoil) ---

    protected override void OnPreRender()
    {
        base.OnPreRender();
        if ( !IsActive ) return;

        if ( IsMine )
        {
            // The gun sits closer to the eye than the scene's near plane, which would cut it open.
            if ( Scene.Camera != null && Scene.Camera.ZNear > 0.5f )
            {
                _cameraNear = Scene.Camera.ZNear;
                Scene.Camera.ZNear = 0.5f;
            }
            UpdateViewModelPose();
            ScaleBob();
            // Read here: before the pose is applied the gun is not where it is drawn
            // The gun's bulk lies between its muzzle and where it leaves the screen, so a new weapon needs no setup
            var lastAnchor = TagAnchor;
            TagAnchor = Scene.Camera != null && VmGunFrame.IsValid() && _vmMuzzleAnchor.IsValid() && Owner?.Controller is { ThirdPerson: false }
                ? Vector2.Lerp( Scene.Camera.PointToScreenNormal( _vmMuzzleAnchor.WorldPosition ), new Vector2( 0.66f, 1f ), IsPistol ? 0.15f : 0.4f )
                : null;
            if ( TagAnchor.HasValue && Config.BodyCentre.HasValue && GetVmRenderer()?.GetBoneObject( Config.BodyBone ) is { } body )
            {
                var point = Scene.Camera.PointToScreenNormal( body.WorldTransform.PointToWorld( Config.BodyCentre.Value ) );
                // Mid-throw the item leaves the screen: the tag stays where it was last seen
                TagAnchor = point.x > 0f && point.x < 1f && point.y > 0f && point.y < 1f ? point : lastAnchor;
            }
            _muzzleInView = TagAnchor.HasValue ? Scene.Camera.WorldTransform.PointToLocal( _vmMuzzleAnchor.WorldPosition ) : null;
            if ( IsAiming ) CwAimBlur.Ensure( Scene );
        }

        // Not in OnUpdate: the body animation has not moved the held gun yet there, so the beam would miss the module
        UpdateLaser();
        UpdateCasings();
    }

    /// <summary>How much to slow the mouse: CW 2.0 turns at about a third of the speed behind a 4x scope.</summary>
    // shortcut: the player controller has to apply this (scripts can't override OnCameraMove), so CwPreferences.LookSensitivity includes it and OnUpdate assigns that
    public float LookScale => IsAiming && !IsHighReady && ScopeZoom >= ScopeSensitivityZoom ? MathF.Pow( ScopeZoom, -0.75f ) : 1f;

    public static float Smooth( float x )
    {
        x = Math.Clamp( x, 0f, 1f );
        return x * x * (3f - 2f * x);
    }

    protected virtual void UpdateViewModelPose()
    {
        var cfg = Config;
        if ( cfg == null ) return;
        var stats = ComputeEffectiveStats();

        float aim = (Shared.MenuIsOpen || IsBusy) ? 0f : AimBlend;
        float cust = _customizeBlend;
        float sprint = _sprintBlend * (1f - aim) * (1f - cust);

        var aimPos = cfg.AimPos + stats.AimPosOffset;
        var aimAng = cfg.AimAng + stats.AimAngOffset;

        var ready = IsPistol ? HighReadyPistolOffset : HighReadyOffset;
        aimPos = Vector3.Lerp( aimPos, (aimPos + ready).WithX( IronsForward + ready.x ), _readyBlend );
        aimAng.roll -= 12f * _readyBlend;

        var posOff = Vector3.Lerp( cfg.HipPos, aimPos, aim );
        posOff = Vector3.Lerp( posOff, cfg.SprintPos, sprint );
        posOff += CwPreferences.GunOffset() * (1f - aim) * (1f - _bipodBlend);
        posOff = Vector3.Lerp( posOff, cfg.CustomizePos, cust );
        posOff += _wallPullbackOffset * (1f - cust) + _recoilKickPos + BipodSwing() * (1f - aim) * (1f - cust);
        // The gun dips its muzzle and rolls away for a quick grenade, and comes back the same way
        float away = 0f;
        if ( _quickVm.IsValid() ) posOff = _quickFrag.Config.HipPos + Vector3.Down * 5f * (1f - Smooth( (Time.Now - _quickAt - QuickSwapSeconds) / 0.15f ));
        else if ( _quickAt > 0f ) away = Smooth( (Time.Now - _quickAt) / QuickSwapSeconds );
        else if ( _quickDone > 0f ) away = 1f - Smooth( (Time.Now - _quickDone) / 0.35f );
        posOff += new Vector3( -1f, -2f, -4.5f ) * away;
        _computedViewModelOffset = posOff;

        var angOff = LerpAngles( cfg.HipAng, aimAng, aim );
        angOff = LerpAngles( angOff, cfg.SprintAng, sprint );
        angOff = LerpAngles( angOff, cfg.CustomizeAng, cust );
        angOff += _recoilKickAng;
        angOff += new Angles( 12f * away, 18f * away, -25f * away );

        // Apply rotation offset on the child "Viewmodel" renderer (which already carries CW2's -90 yaw correction)
        // so Sandbox's ViewModel root keeps native MovementBob, LookInertia, CameraShake, and FOV scaling.
        var smr = GetVmRenderer();
        if ( smr.IsValid() ) smr.GameObject.LocalRotation = angOff.ToRotation() * new Angles( 0f, -90f, 0f ).ToRotation();
    }

    /// <summary>Walking bob in Sandbox's ViewModel, from how far it turned the gun away from the eye: up and down (x), sideways (y).</summary>
    // Its landing tilt turns the gun too, by t, t / 5 and -0.4 t
    public static Vector2 BobIn( Angles turned )
    {
        float up = (turned.roll + 0.4f * turned.pitch) / 0.34f;
        float tilt = turned.pitch + 0.4f * up;
        return new Vector2( up, (0.2f * tilt - turned.yaw) / 0.3f );
    }

    // Sandbox has amounts for its look movement and its landing, but its bob is only on or off. So this adds or takes away the difference.
    // shortcut: takes no arguments because the script engine refused this call with them ("unavailable for these arguments")
    void ScaleBob()
    {
        var vm = ViewModel?.GetComponentInChildren<ViewModel>();
        var gun = GetVmRenderer()?.GameObject;
        if ( !vm.IsValid() || !gun.IsValid() || Scene.Camera == null || gun == vm.GameObject ) return;

        var stats = ComputeEffectiveStats();
        float bob = stats.BobMult * CwPreferences.BobAmount();
        vm.LookInertiaAmount = stats.SwayMult * CwPreferences.SwayAmount();
        vm.JumpLandScale = bob;
        vm.JumpLandTiltScale = bob;

        if ( _bobRestFor != gun )
        {
            _bobRestFor = gun;
            _bobRest = gun.LocalPosition;
        }
        gun.LocalPosition = _bobRest;
        if ( MathF.Abs( bob - 1f ) < 0.001f ) return;

        var eye = Scene.Camera.WorldRotation;
        var root = vm.WorldRotation;
        // The most this speed can give, so nothing else that turns the gun is taken for bob
        float most = MathF.Min( GetHolderHorizontalSpeed(), 320f ) * 0.005f;
        var found = BobIn( (root.Angles() - eye.Angles()).Normal );
        float up = Math.Clamp( found.x, -most, most ) * (bob - 1f);
        float side = Math.Clamp( found.y, -most, most ) * (bob - 1f);

        var turn = root.Inverse * (root.Angles() + new Angles( up * -0.4f, side * -0.3f, up * 0.5f )).ToRotation();
        gun.LocalRotation = turn * gun.LocalRotation;
        gun.WorldPosition += (eye.Forward + Vector3.Up) * (up * 0.1f) + eye.Right * (side * 0.8f);
    }

    static Angles LerpAngles( Angles a, Angles b, float t ) => a + (b - a) * t;

    // --- Effective stats: config + equipped attachments ---

    public CwEffectiveStats ComputeEffectiveStats() => ComputeEffectiveStats( EquippedAttachments );

    /// <summary>The stats with these attachments instead of the mounted ones, for the menu's previews.</summary>
    public CwEffectiveStats ComputeEffectiveStats( IEnumerable<string> attachments )
    {
        var cfg = Config;
        return cfg == null ? new CwEffectiveStats() : CwEffectiveStats.From( cfg, attachments );
    }

    /// <summary>The first mounted attachment that fits, or null.</summary>
    public CwAttachmentConfig FindEquipped( Func<CwAttachmentConfig, bool> fits )
    {
        foreach ( var id in EquippedAttachments )
        {
            var att = CwRegistry.GetAttachment( id );
            if ( att != null && fits( att ) ) return att;
        }
        return null;
    }

    CwAttachmentConfig GetLauncher() => FindEquipped( x => x.IsGrenadeLauncher );

    public bool HasLauncher => GetLauncher() != null;

    /// <summary>With these in hand Sandbox's flashlight stays off: guns, not the knife or grenades. The one place that decides it.</summary>
    bool BlocksFlashlight => IsGun;

    public bool IsGun => Config is { IsProjectile: false } cfg && cfg.Category != "Melee";

    // Sandbox asks on the key and every frame while its light is on. A yes also puts out one that is on, for all players.
    public void OnPlayerFlashlight( PlayerFlashlightEvent e )
    {
        if ( !IsProxy && IsActive && e.Player == Owner && BlocksFlashlight ) e.Cancelled = true;
    }

    /// <summary>In the hands of this machine's own player. The host also runs the guns of NPCs, so !IsProxy alone does not say that.</summary>
    public bool IsMine => !IsProxy && Owner.IsValid();

    public bool HeldByNpc => Holder is Sandbox.Npcs.BaseNpc;

    // --- Firing ---

    public override bool CanPrimaryAttack()
    {
        // The NPC decides when. It has no keys, and works a trigger no faster than five times a second.
        if ( HeldByNpc )
            return IsGun && !IsBusy && !IsFireBlocked() && HasAnyAmmo
                && Time.Now - _lastShotTime >= MathF.Max( ComputeEffectiveStats().ShotSeconds, ActiveFireMode == CwFireMode.Auto ? 0f : 0.2f );

        if ( IsBusy || IsReloading || _grenadePendingThrow || _burstActive ) return false;
        if ( Shared.MenuIsOpen || SprintBlocks ) return false;
        if ( IsFireBlocked() || CwBinds.TakesClick( "attack1" ) ) return false;
        if ( ActiveFireMode == CwFireMode.Safe ) return false;
        if ( LauncherActive ) return LauncherLoaded && Input.Pressed( "attack1" ) && Time.Now - _lastShotTime > 0.4f;

        var cfg = Config;
        if ( cfg == null ) return false;
        if ( cfg.IsProjectile && !CwServerRules.IsOn( CwServerRules.Grenades ) ) return false;
        if ( !HasAnyAmmo ) return false;
        if ( Time.Now - _lastShotTime < ComputeEffectiveStats().ShotSeconds ) return false;

        if ( ActiveFireMode == CwFireMode.Burst && Time.Now < _burstReadyAt ) return false;
        return ActiveFireMode == CwFireMode.Auto || Input.Pressed( "attack1" );
    }

    // The engine's own dry fire looks at its own magazine, which SCW does not use
    bool IsDryFire()
    {
        var cfg = Config;
        if ( cfg == null || cfg.IsProjectile || cfg.Category == "Melee" || ActiveFireMode == CwFireMode.Safe ) return false;
        if ( IsBusy || _burstActive || SprintBlocks || IsFireBlocked() || CwBinds.TakesClick( "attack1" ) ) return false;
        if ( LauncherActive ? LauncherLoaded : HasAnyAmmo ) return false;
        // Not the click that fired the last round
        return Time.Now - _lastShotTime > (LauncherActive ? 0.4f : ComputeEffectiveStats().ShotSeconds);
    }

    public override void PrimaryAttack()
    {
        var cfg = Config;
        if ( IsProxy || cfg == null || !CanPrimaryAttack() ) return;

        if ( LauncherActive )
        {
            FireLauncher();
            return;
        }

        if ( cfg.IsProjectile )
        {
            StartGrenadeThrow( cfg );
            return;
        }

        if ( ActiveFireMode == CwFireMode.Burst && !HeldByNpc )
        {
            _burstActive = true;
            _burstRemaining = Math.Max( 1, cfg.BurstCount );
            return;
        }

        FireShot();
    }

    void PlayLauncherAnim( string name, float speed = 1f )
    {
        if ( !VmLauncher.IsValid() ) return;
        VmLauncher.UseAnimGraph = false;
        VmLauncher.PlaybackRate = speed;
        VmLauncher.Sequence.Name = name;
        VmLauncher.Sequence.Looping = false;
        VmLauncher.Sequence.Time = 0f;
    }

    void FireLauncher()
    {
        var controller = Owner?.Controller;
        if ( controller == null ) return;

        _launcherLoaded = false;
        _lastShotTime = Time.Now;
        var aim = controller.EyeAngles.ToRotation().Forward;
        // Negative, so a buckshot pellet is never taken for one of the gun's own in a hit report
        if ( LauncherRound == CwLauncherRound.Buckshot ) RpcFireBuckshot( controller.EyePosition, aim, Random.Shared.Next(), -(++_launches) );
        else RpcFireProjectile( controller.EyePosition, aim, true, 0 );
        _recoilKickPos += new Vector3( -2f, 0f, 0.3f );
        _punchVelocity -= 45f;
        PlayLauncherAnim( "shoot1" );
        RpcBodyGesture( "b_attack" );
    }

    /// <summary>CW 2.0's 40 mm buckshot: 20 pellets of 12 damage.</summary>
    [Rpc.Broadcast]
    void RpcFireBuckshot( Vector3 origin, Vector3 dir, int seed, int shot )
    {
        if ( !CalledByOwner || !_launchLimit.Allows( 1f, 3f ) ) return;

        var cfg = Config;
        var launcher = GetLauncher();
        if ( cfg == null || launcher == null || !float.IsFinite( origin.LengthSquared ) || !float.IsFinite( dir.LengthSquared ) ) return;

        var ammo = CwRegistry.GetAmmo( "12g" );
        var stats = new CwEffectiveStats
        {
            Pellets = 20,
            Damage = 12f,
            PelletSpread = 3.5f,
            HeadshotMult = 2f,
            MuzzleVelocity = ammo?.MuzzleVelocity ?? 381f,
            Penetration = ammo?.Penetration ?? 1.2f,
        };
        CwServerRules.Apply( stats, cfg );

        bool real = Networking.IsHost && LauncherRound == CwLauncherRound.Buckshot && HostAllowsFrom( origin ) && !HostSeesSprint() && HostTakesLaunch();
        CwBullets.Fire( this, origin, dir.Normal, seed, stats, true, real, "12g", shot );
        PlayShot( string.IsNullOrEmpty( launcher.LauncherBuckshotSound ) ? launcher.LauncherFireSound : launcher.LauncherBuckshotSound );
        BodyGesture( "b_attack" );
    }

    bool HostTakesLaunch()
    {
        if ( LauncherGrenades <= 0 || Time.Now < _hostNextLaunch ) return false;
        LauncherGrenades--;
        // Half a second short of the reload, so uneven lag never eats an honest shot
        _hostNextLaunch = Time.Now + LauncherReloadSeconds - 0.5f;
        return true;
    }

    [Rpc.Host]
    public void ServerCycleRound()
    {
        if ( !CalledByOwner || !HasLauncher ) return;
        LauncherRound = (CwLauncherRound)(((int)LauncherRound + 1) % 3);
    }

    void ReloadLauncher()
    {
        if ( _launcherLoaded || LauncherGrenades <= 0 ) return;

        // Loaded at once, but IsCwReloading holds fire until the time is up
        _launcherLoaded = true;
        float speed = CwServerRules.Get( CwServerRules.Reload );
        _launcherReloadUntil = Time.Now + LauncherReloadSeconds / speed;
        IsAiming = false;
        PlayLauncherAnim( "reload", speed );
        _animSounds = GetLauncher()?.LauncherReloadSounds;
        _animSoundIndex = 0;
        _animSoundStart = Time.Now;
        _animSoundSpeed = speed;
        RpcBodyGesture( "b_reload" );
        // By then its animation has dropped the empty case out of view
        RpcDropCasings( 1, 0.6f / speed, true );
    }

    [Rpc.Broadcast]
    void BroadcastLauncherSound()
    {
        if ( Rpc.Caller != null && !Rpc.Caller.IsHost ) return;
        PlayShot( GetLauncher()?.LauncherFireSound );
    }

    void StartGrenadeThrow( CwWeaponConfig cfg )
    {
        _grenadePendingThrow = true;
        _lastShotTime = Time.Now;

        PlayViewModelAnim( cfg.AnimPinPull, looping: false );
        _grenadeThrowAt = Time.Now + ViewModelAnimSeconds();
    }

    void UpdatePendingGrenadeThrow()
    {
        if ( IsProxy ) return;
        if ( !_grenadePendingThrow )
        {
            // The next one, once the throw has played out
            if ( Config is { IsProjectile: true } && ShotsInMagazine == 0 && _reloadFinishTime <= 0f && !IsBusy )
            {
                if ( ReserveAmmo > 0 ) Reload();
                else RemoveIfSpent();
            }
            return;
        }
        // Held until the button is let go
        if ( Time.Now < _grenadeThrowAt || Input.Down( "attack1" ) ) return;

        _grenadePendingThrow = false;
        var cfg = Config;
        // A safezone may have been entered while holding it. The idle return puts the pin back.
        if ( cfg == null || IsFireBlocked() ) return;

        PlayViewModelAnim( cfg.AnimFire, looping: false );
        _busyUntil = Time.Now + ViewModelAnimSeconds();
        FireShot();
    }

    CwWeaponBase FindQuickGrenade()
    {
        foreach ( var gun in Owner.GameObject.Components.GetAll<CwWeaponBase>( FindMode.EverythingInSelfAndDescendants ) )
        {
            if ( gun.Config is not { IsProjectile: true, GrenadeEffect: CwGrenadeEffect.Explode } ) continue;
            gun.InitAmmo();
            if ( gun.HasAnyAmmo || gun.ReserveAmmo > 0 ) return gun;
        }
        return null;
    }

    public void RemoveIfSpent()
    {
        // As in CW 2.0, the last throw takes the grenade out of the inventory
        if ( Config is { IsProjectile: true } && !HasAnyAmmo && ReserveAmmo <= 0 ) Inventory?.Remove( this );
    }

    public bool SpendGrenade()
    {
        if ( ReserveAmmo <= 0 ) return SpendRound();
        ReserveAmmo--;
        return true;
    }

    /// <summary>CW 2.0's quick grenade: the gun goes down, a frag is pulled and thrown, the gun comes back.</summary>
    void StartQuickGrenade()
    {
        var cfg = Config;
        var controller = Owner?.Controller;
        if ( cfg == null || controller == null || cfg.IsProjectile || cfg.Category == "Melee" ) return;
        if ( IsBusy || IsReloading || _burstActive || BipodDeployed || IsFireBlocked() || Time.Now < _quickDone + 0.3f ) return;
        if ( !CwServerRules.IsOn( CwServerRules.Grenades ) ) return;

        var frag = FindQuickGrenade();
        if ( frag == null ) return;
        // Not into a wall right in front
        var eye = controller.EyePosition;
        if ( Scene.Trace.Ray( eye, eye + controller.EyeAngles.ToRotation().Forward * 30f )
            .IgnoreGameObjectHierarchy( Owner.GameObject )
            .WithoutTags( "trigger", "playerclip" )
            .Run().Hit ) return;

        _quickFrag = frag;
        _quickAt = Time.Now;
        _quickStep = 0;
        IsAiming = false;
        PlayHeld( HolsterSoundPath );
    }

    void UpdateQuickGrenade()
    {
        if ( _quickAt <= 0f || IsProxy ) return;
        float time = Time.Now - _quickAt;

        if ( !_quickFrag.IsValid() || time >= 1.55f )
        {
            EndQuickGrenade();
            return;
        }

        if ( _quickStep == 0 && time >= QuickSwapSeconds )
        {
            ShowQuickGrenade();
            _quickStep = 1;
        }
        if ( _quickStep == 1 && time >= QuickSwapSeconds + 0.33f )
        {
            PlayHeld( PinPullSoundPath );
            _quickStep = 2;
        }
        if ( _quickStep == 2 && time >= 0.85f )
        {
            PlayQuickAnim( _quickFrag.Config.AnimFire );
            RpcBodyGesture( "b_attack" );
            _quickStep = 3;
        }
        if ( _quickStep == 3 && time >= 0.9f )
        {
            _quickStep = 4;
            var controller = Owner?.Controller;
            if ( controller == null || IsFireBlocked() ) return;
            RpcQuickThrow( _quickFrag, controller.EyePosition, controller.EyeAngles.ToRotation().Forward );
            // The host's count arrives when the grenade is next drawn
            if ( !Networking.IsHost ) _quickFrag.SpendGrenade();
        }
    }

    void ShowQuickGrenade()
    {
        var prefab = _quickFrag.ViewModelPrefab;
        if ( !ViewModel.IsValid() || !prefab.IsValid() ) return;

        foreach ( var child in ViewModel.Children.Where( x => x.Enabled ).ToArray() )
        {
            child.Enabled = false;
            _quickHidden.Add( child );
        }
        _quickVm = prefab.Clone( new CloneConfig { Parent = ViewModel, StartEnabled = true } );
        _quickVm.LocalTransform = new Transform( Vector3.Zero );
        _quickVm.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
        // The gun's own view model places the pair of them
        foreach ( var model in _quickVm.Components.GetAll<ViewModel>( FindMode.EverythingInSelfAndDescendants ).ToArray() ) model.Enabled = false;
        PlayQuickAnim( _quickFrag.Config.AnimPinPull );
    }

    void PlayQuickAnim( string name )
    {
        var smr = _quickVm.IsValid() ? _quickVm.Components.Get<SkinnedModelRenderer>( FindMode.EverythingInSelfAndDescendants ) : null;
        if ( !smr.IsValid() || string.IsNullOrEmpty( name ) ) return;
        smr.UseAnimGraph = false;
        smr.Sequence.Name = name;
        smr.Sequence.Looping = false;
        smr.Sequence.Time = 0f;
    }

    void EndQuickGrenade()
    {
        if ( _quickAt <= 0f ) return;
        _quickAt = 0f;
        _quickDone = Time.Now;
        _busyUntil = MathF.Max( _busyUntil, Time.Now + 0.3f );
        if ( _quickVm.IsValid() ) _quickVm.Destroy();
        foreach ( var child in _quickHidden )
            if ( child.IsValid() ) child.Enabled = true;
        _quickHidden.Clear();
        if ( _quickStep == 4 && _quickFrag.IsValid() ) _quickFrag.RemoveIfSpent();
    }

    [Rpc.Host]
    void RpcQuickThrow( CwWeaponBase frag, Vector3 origin, Vector3 dir )
    {
        if ( !CalledByOwner || !frag.IsValid() || frag.Owner != Owner || Owner?.Controller == null ) return;
        if ( frag.Config is not { IsProjectile: true, GrenadeEffect: CwGrenadeEffect.Explode } cfg ) return;

        frag.InitAmmo();
        bool fits = Time.Now >= _hostNextQuick && CwServerRules.IsOn( CwServerRules.Grenades ) && float.IsFinite( dir.LengthSquared ) && HostAllowsFrom( origin );
        if ( !fits || !frag.SpendGrenade() )
        {
            // The thrower has already counted it as gone
            frag.SendAmmo();
            return;
        }
        _hostNextQuick = Time.Now + 1.5f;
        CwAttachmentConfig byHand = null;
        SpawnProjectile( cfg, frag.ComputeEffectiveStats(), origin, dir.Normal, byHand );
        frag.SendAmmo();
    }

    void UpdateBurst()
    {
        if ( !_burstActive || IsProxy ) return;

        if ( Config == null || IsBusy || Shared.MenuIsOpen || SprintBlocks || IsFireBlocked() || !HasAnyAmmo )
        {
            _burstActive = false;
            return;
        }

        float shotSeconds = ComputeEffectiveStats().ShotSeconds;
        if ( Time.Now - _lastShotTime < shotSeconds ) return;

        FireShot();
        _burstRemaining--;
        if ( _burstRemaining > 0 ) return;
        _burstActive = false;
        // CW 2.0's BurstCooldownMul
        _burstReadyAt = Time.Now + 1.75f * shotSeconds;
    }

    void FireShot()
    {
        var cfg = Config;
        if ( cfg == null ) return;

        var stats = ComputeEffectiveStats();

        if ( !SpendRound() ) return;
        AmmoAction++;

        float baseSpread = SpreadNow( stats, cfg );
        CurrentSpreadDegrees = baseSpread;
        // CW 2.0 halves the build-up on a bipod and in bursts
        float steady = BipodDeployed ? 0.5f : 1f;
        float perShot = stats.SpreadPerShot * steady * (ActiveFireMode == CwFireMode.Burst ? 0.5f : 1f);
        _spreadIncrease = MathF.Min( _spreadIncrease + perShot, stats.MaxSpreadInc * steady );

        var controller = Owner?.Controller;
        if ( controller != null )
        {
            var origin = controller.EyePosition;
            var aimed = controller.EyeAngles.ToRotation().Forward;

            if ( cfg.IsProjectile ) RpcFireProjectile( origin, ApplySpread( aimed, baseSpread ), false, AmmoAction );
            else
            {
                FireBullets( cfg, stats, origin, aimed, baseSpread );
                ApplyRecoil( controller, stats );
                ApplyViewModelRecoilKick( stats );
                PlayFireAnim( cfg );
                SpawnMuzzleFx( stats.IsSuppressed );
            }
        }
        else if ( HeldByNpc )
        {
            var aim = AimRay;
            FireBullets( cfg, stats, aim.Position, aim.Forward, baseSpread );
        }

        if ( cfg.IsProjectile ) RpcBodyGesture( "b_attack" );
        // Counts from when the shot was due, or every gun fires slower at a low frame rate
        float due = _lastShotTime + stats.ShotSeconds;
        _lastShotTime = Time.Now - due < Time.Delta * 1.5f ? due : Time.Now;
    }

    void FireBullets( CwWeaponConfig cfg, CwEffectiveStats stats, Vector3 origin, Vector3 aimed, float spread )
    {
        // Shotguns open up their whole pattern instead of moving a tight one around
        bool pattern = stats.Pellets > 1;
        int tracerEvery = CwRegistry.GetAmmo( cfg.AmmoType )?.TracerEvery ?? 3;
        _shotsFired++;
        RpcFireBullets( origin, pattern ? aimed : ApplySpread( aimed, spread ), Random.Shared.Next(), tracerEvery > 0 && _shotsFired % tracerEvery == 0, pattern ? spread : 0f, AmmoAction );
    }

    void PlayFireAnim( CwWeaponConfig cfg )
    {
        if ( !(IsAiming && !IsHighReady ? cfg.AimFireAnimation : cfg.HipFireAnimation) ) return;

        string seq = cfg.AnimFire;
        if ( cfg.AnimFireVariants.Count > 0 ) seq = cfg.AnimFireVariants[Random.Shared.Next( cfg.AnimFireVariants.Count )];
        PlayViewModelAnim( seq, looping: false, cfg.FireAnimSpeed );
    }

    // CW 2.0's makeVMRecoil: the view does most of the moving, the gun only gets a nudge that grows with sustained fire
    void ApplyViewModelRecoilKick( CwEffectiveStats stats )
    {
        var cfg = Config;
        _boltOffset = cfg.BoltOffset;
        if ( BipodDeployed || (IsAiming && !IsHighReady && !cfg.AimKick) ) return;

        _kickIntensity = MathF.Min( 1f, _kickIntensity + stats.RecoilPitch * 0.15f );
        _kickLowerSpeed = 0f;
        _recoilRestoreSpeed = 5f;

        float power = Math.Clamp( stats.RecoilPitch, 0.3f, 1.8f ) * (0.25f + 0.75f * _kickIntensity);
        float up = Random.Shared.Float( 0.6f, 0.8f ) * power;
        float side = Random.Shared.Float( -0.1f, 0.1f ) * power;
        var pos = cfg.KickPosScale;
        var ang = cfg.KickAngScale;
        _recoilKickPos = new Vector3( Random.Shared.Float( -1.7f, -1.5f ) * power * pos.x, -up * pos.z - side * pos.y, -up * pos.z );
        _recoilKickAng = new Angles( -up * 5f * ang.pitch, side * ang.yaw, Random.Shared.Float( -1.25f, 1.25f ) * power * ang.roll );
        if ( !IsAiming || IsHighReady ) return;
        // Straight back, or the sight leaves the target
        _recoilKickPos = new Vector3( _recoilKickPos.x * 0.5f, 0f, 0f );
        _recoilKickAng = Angles.Zero;
    }

    void SpawnMuzzleFx( bool suppressed )
    {
        if ( suppressed ) return;

        var vmComp = ViewModel?.GetComponentInChildren<ViewModel>();
        if ( !vmComp.IsValid() ) return;

        if ( _vmMuzzleAnchor.IsValid() ) vmComp.MuzzleGameObject = _vmMuzzleAnchor;
        vmComp.OnAttack();
    }

    /// <summary>
    /// Every machine flies the same bullets, so all see the tracers and impacts, but only the host's do damage, and only
    /// for a shot the gun could have fired. Which player a bullet hit is what the shooter saw, if the host's copy agrees.
    /// </summary>
    [Rpc.Broadcast]
    void RpcFireBullets( Vector3 origin, Vector3 dir, int seed, bool tracer, float patternSpread, int action )
    {
        if ( !CalledByOwner ) return;

        var cfg = Config;
        if ( cfg == null || cfg.IsProjectile || !float.IsFinite( origin.LengthSquared ) || !float.IsFinite( dir.LengthSquared ) ) return;
        // Twice the gun's own rate, which leaves room for attachments that raise it
        float perSecond = cfg.FireRateRpm / 30f;
        if ( !_shotLimit.Allows( perSecond, perSecond + 5f ) ) return;

        var stats = ComputeEffectiveStats();
        stats.PelletSpread += Math.Clamp( patternSpread, 0f, 30f );
        CwBullets.Fire( this, origin, dir.Normal, seed, stats, tracer, Networking.IsHost && HostAcceptsShot( origin, stats, action ) );

        PlayShot( stats.IsSuppressed && !string.IsNullOrEmpty( stats.SuppressedFireSound ) ? stats.SuppressedFireSound : stats.FireSound );
        BodyGesture( "b_attack" );
        if ( cfg.ReloadEjectTime <= 0f ) QueueCasings( 1, cfg.EjectDelay / cfg.FireAnimSpeed, false, false );
    }

    void QueueCasings( int count, float delay, bool drop, bool launcher )
    {
        _casings = count;
        _casingsAt = Time.Now + delay;
        _casingsDrop = drop;
        _launcherCasing = launcher;
    }

    /// <summary>The cases a reload drops, for everyone who sees the gun.</summary>
    [Rpc.Broadcast]
    void RpcDropCasings( int count, float delay, bool launcher )
    {
        if ( !CalledByOwner || !_gestureLimit.Allows( 10f, 20f ) ) return;
        QueueCasings( Math.Clamp( count, 0, 12 ), delay, true, launcher );
    }

    static Transform HeldGun( SkinnedModelRenderer smr, CwWeaponConfig cfg )
    {
        return smr.TryGetBoneTransform( cfg.BodyBone, out var bone )
            ? bone.WithRotation( bone.Rotation * cfg.GunFrame.ToRotation() )
            : smr.WorldTransform;
    }

    // Called once the gun is where this frame draws it, or the casing would leave from where it was
    void UpdateCasings()
    {
        if ( _casings <= 0 || Time.Now < _casingsAt ) return;
        int count = _casings;
        _casings = 0;

        var cfg = Config;
        var from = _launcherCasing ? cfg?.UnderbarrelMountPos + Vector3.Down * 5f : cfg?.EjectPos;
        // Put away before the action was worked
        if ( from == null || Time.Now > _casingsAt + 0.5f || Scene.Camera == null ) return;

        Transform gun;
        if ( !IsProxy && Owner?.Controller is { ThirdPerson: false } && VmGunFrame.IsValid() )
        {
            gun = VmGunFrame.WorldTransform;
        }
        else
        {
            var smr = GetWmRenderer();
            if ( !smr.IsValid() ) return;
            gun = HeldGun( smr, cfg );
        }

        var at = new Transform( gun.PointToWorld( from.Value ), gun.Rotation );
        if ( Scene.Camera.WorldPosition.Distance( at.Position ) > CwCasings.Range ) return;

        var ammo = CwRegistry.GetAmmo( cfg.AmmoType );
        var size = _launcherCasing ? new Vector2( 46f, 41f ) : ammo?.Casing ?? new Vector2( 45f, 9.6f );
        bool straight = ammo != null && size.y < ammo.BulletDiameter + 1.5f;
        var carried = Owner?.Controller?.Velocity ?? Vector3.Zero;
        for ( int i = 0; i < count; i++ )
        {
            var thrown = _casingsDrop
                ? Vector3.Down * 70f + Vector3.Random * 12f
                : gun.Rotation * new Vector3( Random.Shared.Float( 5f, 35f ), Random.Shared.Float( -90f, -60f ), Random.Shared.Float( 60f, 95f ) );
            // Side by side, as they sat in the cylinder
            var place = count > 1 ? at.WithPosition( at.Position + Vector3.Random * 0.5f ) : at;
            CwCasings.Throw( place, carried + thrown, size, straight );
        }
    }

    /// <summary>Host: whether the holder can be shooting from there, with this gun in hand.</summary>
    bool HostAllowsFrom( Vector3 origin )
    {
        // Only the host runs an NPC's gun, so there is no player to check. A game that took one over is a proxy here and gets nothing.
        if ( HeldByNpc ) return !IsProxy && IsActive && !IsFireBlocked();

        var shooter = Owner?.Controller;
        if ( shooter == null || !IsActive || IsFireBlocked() ) return false;

        // 200 units allows for lag while sprinting. Further than a sprint explains, it may not be behind a wall either.
        float off = origin.Distance( shooter.EyePosition );
        if ( !(off < 200f) ) return false;
        return off < 60f || !Scene.Trace.Ray( shooter.EyePosition, origin )
            .IgnoreGameObjectHierarchy( Owner.GameObject )
            .WithoutTags( "player", "playercontroller", "trigger", "playerclip" )
            .Run().Hit;
    }

    /// <summary>Host: a remote holder shoots while sprinting. The host's own gun never gets this far.</summary>
    bool HostSeesSprint() => IsProxy && LowersForSprint && Owner?.Controller is { } runner && CwHitCheck.IsSprinting( runner );

    bool HostAcceptsShot( Vector3 origin, CwEffectiveStats stats, int action )
    {
        HostHeard( action );
        // Refills at the gun's rate and holds a third of a second of fire, so uneven lag never eats an honest shot
        _hostShotBudget = MathF.Min( MathF.Max( 3f, stats.Rpm / 60f * 0.35f ), _hostShotBudget + (Time.Now - _hostLastShot) * stats.Rpm / 60f );
        _hostLastShot = Time.Now;
        bool fits = _hostShotBudget >= 1f && HostAllowsFrom( origin ) && !HostSeesSprint() && HostSpends();
        if ( fits ) _hostShotBudget -= 1f;
        else SendAmmo();
        return fits;
    }

    // --- The host's ammo count ---

    /// <returns>False on an empty gun.</returns>
    bool SpendRound()
    {
        // Shooting ends a reload
        _hostReloadAt = 0f;
        if ( ShotsInMagazine > 0 ) ShotsInMagazine--;
        else if ( HasChamberedRound ) HasChamberedRound = false;
        else return false;
        return true;
    }

    /// <summary>Host: takes the round of a shot. The host's own gun already did, in FireShot.</summary>
    bool HostSpends() => !IsProxy || SpendRound();

    /// <summary>Host: a refused shot counts as heard too, or the holder would take its round off again.</summary>
    void HostHeard( int action )
    {
        if ( IsProxy ) AmmoAction = action;
    }

    /// <summary>Host: tells a remote holder what is really in the gun.</summary>
    public void SendAmmo()
    {
        if ( Networking.IsHost && IsProxy && _ammoReady ) RpcAmmo( ShotsInMagazine, ReserveAmmo, HasChamberedRound, AmmoAction );
    }

    [Rpc.Owner]
    void RpcAmmo( int magazine, int reserve, bool chambered, int action )
    {
        if ( Rpc.Caller != null && !Rpc.Caller.IsHost ) return;
        // From before the last reload, which gets an answer of its own
        if ( action < _lastLoad ) return;

        ShotsInMagazine = magazine;
        ReserveAmmo = reserve;
        HasChamberedRound = chambered;
        // Shots the host had not heard of yet
        for ( int i = action; i < AmmoAction; i++ ) SpendRound();
    }

    [Rpc.Host]
    void RpcAskAmmo( int action )
    {
        if ( !CalledByOwner || !IsProxy ) return;
        AmmoAction = action;
        SendAmmo();
    }

    [Rpc.Host]
    void RpcStartReload()
    {
        var cfg = Config;
        if ( !CalledByOwner || !IsProxy || cfg == null ) return;
        _hostReloadAt = Time.Now;
        _hostReloadEmpty = !HasAnyAmmo;
        _hostNextShell = Time.Now + cfg.ReloadStartTime / ReloadRate( cfg );
    }

    [Rpc.Host]
    void RpcLoadShell( int action )
    {
        var cfg = Config;
        if ( !CalledByOwner || !IsProxy || cfg == null ) return;
        AmmoAction = action;
        // A little early is lag that came and went. Too early or too many is not loaded, and the answer says so.
        if ( cfg.ShellReload && _hostReloadAt > 0f && IsActive && Time.Now > _hostNextShell - 0.2f
            && ShotsInMagazine < ComputeEffectiveStats().MagSize && ReserveAmmo > 0 )
        {
            _hostNextShell += cfg.InsertShellTime / ReloadRate( cfg );
            LoadShell();
        }
        SendAmmo();
    }

    [Rpc.Host]
    void RpcFinishReload( int action )
    {
        var cfg = Config;
        if ( !CalledByOwner || !IsProxy || cfg == null ) return;
        AmmoAction = action;
        var stats = ComputeEffectiveStats();
        float needed = cfg.ShellReload ? 0f : (_hostReloadEmpty ? stats.ReloadEmpty : stats.ReloadTac) * 0.8f - 0.1f;
        if ( _hostReloadAt > 0f && IsActive && Time.Now - _hostReloadAt >= needed ) FinishReload( cfg, _hostReloadEmpty );
        _hostReloadAt = 0f;
        SendAmmo();
    }

    void LoadShell()
    {
        ShotsInMagazine++;
        ReserveAmmo--;
    }

    /// <summary>Fills the magazine, unless it was loaded shell by shell, and chambers a round if the gun was empty.</summary>
    void FinishReload( CwWeaponConfig cfg, bool empty )
    {
        if ( !cfg.ShellReload )
        {
            int rounds = Math.Min( Math.Max( 0, ComputeEffectiveStats().MagSize - ShotsInMagazine ), ReserveAmmo );
            ShotsInMagazine += rounds;
            ReserveAmmo -= rounds;
        }

        if ( !empty || !cfg.Chamberable || HasChamberedRound || ShotsInMagazine <= 0 ) return;
        ShotsInMagazine--;
        HasChamberedRound = true;
    }

    /// <summary>Shooter to host: on my screen this bullet hit a player there. The host's copy of the bullet and where that player just was have to agree.</summary>
    [Rpc.Host]
    public void RpcClaimHit( int shot, int pellet, PlayerController victim, Vector3 at, bool head )
    {
        if ( !CalledByOwner || !victim.IsValid() || victim == Owner?.Controller || !float.IsFinite( at.LengthSquared ) ) return;
        // Every pellet reports for itself
        if ( !_claimLimit.Allows( 200f, 200f ) ) return;

        float seconds = CwHitCheck.SecondsBack( Rpc.Caller?.Ping ?? 0f );
        if ( !CwHitCheck.WasThere( victim, at, seconds, false ) ) return;
        CwBullets.Claim( this, shot, pellet, new CwHitClaim { Victim = victim, At = at, Head = head && CwHitCheck.WasThere( victim, at, seconds, true ) } );
    }

    /// <summary>Who gets the credit for a kill.</summary>
    public GameObject DamageAttacker => Attacker ?? Owner?.GameObject ?? GameObject;

    /// <summary>Host to shooter: a bullet hit something that takes damage.</summary>
    [Rpc.Owner]
    public void RpcConfirmHit( bool headshot )
    {
        if ( !IsMine || (Rpc.Caller != null && !Rpc.Caller.IsHost) ) return;
        Shared.RaiseHitmarker( headshot );
    }

    /// <summary>Host: spare rounds, from an ammo box.</summary>
    public void GiveReserve( int rounds )
    {
        if ( !Networking.IsHost ) return;
        ReserveAmmo += Math.Max( 0, rounds );
        SendAmmo();
    }

    /// <summary>Where a bullet seems to leave the gun on this machine.</summary>
    public Vector3 GetVisualMuzzle( Vector3 fallback )
    {
        if ( !IsProxy && _muzzleInView.HasValue && Owner?.Controller is { ThirdPerson: false } ) return Scene.Camera.WorldTransform.PointToWorld( _muzzleInView.Value );
        // The middle of the held gun, which every weapon has
        var world = GetWmRenderer();
        return world.IsValid() ? world.Bounds.Center : fallback;
    }

    [Rpc.Broadcast]
    void RpcBodyGesture( string name )
    {
        if ( !CalledByOwner || !_gestureLimit.Allows( 10f, 20f ) ) return;
        BodyGesture( name );
    }

    // Set() leaves the body graph untouched, only a trigger starts the gesture
    void BodyGesture( string name ) => HolderRenderer?.Animation.Parameters.TryTrigger( name );

    [Rpc.Host]
    void RpcFireProjectile( Vector3 origin, Vector3 dir, bool launched, int action )
    {
        if ( !CalledByOwner ) return;

        var cfg = Config;
        if ( cfg == null ) return;

        // The caller's own machine sent these, so check them
        if ( !launched ) HostHeard( action );
        bool fits = float.IsFinite( dir.LengthSquared ) && HostAllowsFrom( origin );
        if ( !launched ) fits = fits && cfg.IsProjectile && CwServerRules.IsOn( CwServerRules.Grenades ) && HostSpends();
        if ( !fits )
        {
            SendAmmo();
            return;
        }
        dir = dir.Normal;

        var launcher = launched ? GetLauncher() : null;
        if ( launched )
        {
            if ( launcher == null || LauncherRound == CwLauncherRound.Buckshot || HostSeesSprint() || !HostTakesLaunch() ) return;
            BroadcastLauncherSound();
        }

        SpawnProjectile( cfg, ComputeEffectiveStats(), origin, dir, launcher );
    }

    /// <summary>Host: a grenade leaves the holder. <paramref name="launcher"/> is null for one thrown by hand.</summary>
    public void SpawnProjectile( CwWeaponConfig cfg, CwEffectiveStats stats, Vector3 origin, Vector3 dir, CwAttachmentConfig launcher )
    {
        var shooter = Owner.Controller;
        bool launched = launcher != null;
        var go = new GameObject( true, "cw_projectile" );
        go.WorldPosition = origin + dir * 28f;
        go.WorldRotation = Rotation.LookAt( dir );

        var rb = go.Components.Create<Rigidbody>();
        rb.Velocity = launched ? dir * LauncherSpeed : shooter.Velocity + dir * 920f + Vector3.Up * 150f;
        // A launched grenade flies nose first
        rb.AngularVelocity = launched ? Vector3.Zero : go.WorldRotation * new Vector3( Random.Shared.Float( -4f, 4f ), Random.Shared.Float( 8f, 14f ), Random.Shared.Float( -4f, 4f ) );
        rb.EnhancedCcd = true;

        var mr = go.Components.Create<ModelRenderer>();
        string nadePath = launched ? launcher.LauncherGrenadeModel : cfg.WorldModelPath;
        var nadeModel = !string.IsNullOrEmpty( nadePath ) ? Model.Load( nadePath ) : null;
        if ( nadeModel != null ) mr.Model = nadeModel;
        else
        {
            mr.Model = Model.Load( "models/dev/sphere.vmdl" );
            mr.Tint = new Color( 0.25f, 0.35f, 0.22f, 1f );
            go.WorldScale = new Vector3( 0.12f, 0.12f, 0.12f );
        }

        // The grenade's own shape, so it tumbles and comes to rest like a dropped prop
        var shape = go.Components.Create<BoxCollider>();
        shape.Center = mr.Model.Bounds.Center;
        shape.Scale = mr.Model.Bounds.Size;
        shape.Elasticity = 0.4f;
        shape.Friction = 0.6f;

        var fuse = go.Components.Create<CwProjectileFuse>();
        fuse.FuseSeconds = cfg.ProjectileFuseSeconds;
        fuse.Radius = cfg.ProjectileRadius;
        fuse.Damage = stats.Damage;
        fuse.Effect = cfg.GrenadeEffect;
        fuse.ExplodeSound = cfg.ExplodeSound;
        fuse.Attacker = DamageAttacker;
        if ( launched )
        {
            fuse.ExplodeOnImpact = true;
            fuse.FuseSeconds = 10f;
            fuse.Radius = LauncherRadius;
            fuse.Damage = LauncherDamage;
            fuse.Effect = CwGrenadeEffect.Explode;
            if ( LauncherRound == CwLauncherRound.Smoke )
            {
                fuse.Radius = SmokeRoundRadius;
                fuse.Effect = CwGrenadeEffect.Smoke;
                fuse.ExplodeSound = SmokeRoundSound;
            }
        }

        if ( !string.IsNullOrEmpty( cfg.BounceSound ) )
        {
            go.Components.Create<CwGrenadeBounceAudio>().BounceSound = cfg.BounceSound;
        }

        go.NetworkSpawn();
    }

    /// <summary>Damps strong guns. Measured without the server's recoil rule, so that 2x is twice the climb. Above 700 rpm every extra round adds its full climb.</summary>
    public static float RecoilDamping( CwEffectiveStats stats )
        => MathF.Pow( MathF.Max( stats.RecoilPitch / MathF.Max( stats.RecoilRule, 0.01f ), 0.1f ) / 0.95f, -0.45f ) * MathF.Min( 1f, 545f / Math.Clamp( stats.Rpm, 1f, 700f ) );

    // CW 2.0's MakeRecoil: half of the climb stays, the rest is a punch that swings back
    void ApplyRecoil( PlayerController controller, CwEffectiveStats stats )
    {
        float mod = 1f;
        if ( controller.IsDucking ) mod *= 0.75f;
        if ( IsAiming ) mod *= 0.85f;
        if ( ActiveFireMode == CwFireMode.Burst ) mod *= 0.85f;
        if ( BipodDeployed ) mod *= 0.3f;
        else if ( IsRested ) mod *= 0.5f;
        // Tuned to the M1911 (0.95 at 545 rpm), which feels right: bigger calibres kick less than in proportion, and fast guns less per shot
        mod *= RecoilDamping( stats );
        // Holding the trigger walks the aim off the target, sights included, so it has to be pulled back
        float climb = ActiveFireMode == CwFireMode.Semi ? 1f : 2f;

        var angles = controller.EyeAngles;
        angles.pitch -= stats.RecoilPitch * 0.5f * mod * climb;
        angles.yaw += Random.Shared.Float( -1f, 1f ) * stats.RecoilYaw * mod * climb;
        controller.EyeAngles = angles;
        // Sustained fire settles at MaxPunch instead of stacking up
        _punchVelocity -= stats.RecoilPitch * 1.25f * 20f * mod * Math.Clamp( 1f + _punch / (MaxPunch * MathF.Max( stats.RecoilRule, 0.01f )), 0f, 1f );
    }

    // --- Stance: high ready, resting on cover, bipod ---

    [Sync]
    public bool HighReadyOn { get; set; }
    [Sync]
    public bool BipodDeployed { get; set; }

    public bool IsHighReady => HighReadyOn && CanHighReady;
    public bool CanHighReady => IsAiming && !BipodDeployed && !LauncherActive;
    /// <summary>Aiming over something just below the gun, which takes some of the recoil.</summary>
    public bool IsRested { get; private set; }
    public bool CanDeployBipod { get; private set; }

    protected bool IsPistol => Config?.Slot == 2;
    /// <summary>How far forward the gun is held behind its iron sights, whatever optic is on.</summary>
    protected virtual float IronsForward => Config?.AimPos.x ?? 0f;

    void UpdateStance()
    {
        var controller = Owner?.Controller;
        if ( controller == null ) return;

        var bipod = FindEquipped( x => x.IsBipod );
        if ( bipod != null ) MeasureBipod( controller, bipod );
        IsRested = IsAiming && !BipodDeployed && CwCover.CanRest( controller );
        Vector3? stand = bipod != null && !BipodDeployed && !IsBusy && !Shared.MenuIsOpen && !LauncherActive ? CwCover.BipodSurface( controller, _bipodFeet ) : null;
        CanDeployBipod = stand.HasValue;

        if ( BipodDeployed && (bipod == null || LauncherActive || controller.Velocity.Length > 10f || controller.EyePosition.Distance( _deployEye ) > 4f || !CwCover.BipodHolds( controller, _bipodStand )) )
        {
            MoveBipod( false );
            return;
        }

        bool bipodKey = CwBinds.Pressed( CwBinds.Bipod );
        bool readyKey = CwBinds.Pressed( CwBinds.HighReady );
        if ( (!bipodKey && !readyKey) || _switchingLauncher || Shared.MenuIsOpen || (Input.Down( "attack1" ) && !CwBinds.TakesClick( "attack1" )) ) return;

        if ( bipodKey && BipodDeployed )
        {
            if ( !IsBusy ) MoveBipod( false );
        }
        else if ( bipodKey && CanDeployBipod )
        {
            _deployEye = controller.EyePosition;
            _deployAngles = controller.EyeAngles;
            _bipodStand = stand.Value;
            MoveBipod( true );
        }
        else if ( readyKey && IsAiming && !BipodDeployed )
            HighReadyOn = !HighReadyOn;
    }

    void MoveBipod( bool deploy )
    {
        BipodDeployed = deploy;
        CanDeployBipod = false;
        _burstActive = false;
        _busyUntil = MathF.Max( _busyUntil, Time.Now + BipodSeconds );
        PlayHeld( deploy ? AttachSoundPath : DetachSoundPath );
    }

    // Only at the hip and at rest, because every other pose moves the gun
    void MeasureBipod( PlayerController controller, CwAttachmentConfig bipod )
    {
        if ( !_vmMuzzleAnchor.IsValid() || Scene.Camera == null || controller.ThirdPerson || BipodDeployed || IsBusy ) return;
        if ( MathF.Max( MathF.Max( AimBlend, _bipodBlend ), MathF.Max( _sprintBlend, _customizeBlend ) ) > 0.01f ) return;

        var feet = _vmBipod.IsValid()
            ? _vmBipod.WorldTransform.PointToWorld( new Vector3( 0f, 0f, _vmBipod.Model.Bounds.Mins.z ) )
            : _vmMuzzleAnchor.WorldTransform.PointToWorld( bipod.BipodFeet );
        _bipodFeet = Scene.Camera.WorldTransform.PointToLocal( feet ) - _computedViewModelOffset + (Config?.HipPos ?? Vector3.Zero);
    }

    // The gun stays on its feet while the view turns, so it slides across the screen
    Vector3 BipodSwing()
    {
        var controller = Owner?.Controller;
        if ( _bipodBlend <= 0f || controller == null ) return Vector3.Zero;
        return (controller.EyeAngles.ToRotation().Inverse * (_bipodStand - controller.EyePosition) - _bipodFeet) * _bipodBlend;
    }

    void LimitBipodView()
    {
        var controller = Owner?.Controller;
        if ( !BipodDeployed || controller == null ) return;

        var angles = controller.EyeAngles;
        angles.yaw = _deployAngles.yaw + Math.Clamp( MathX.DeltaDegrees( _deployAngles.yaw, angles.yaw ), -BipodYaw, BipodYaw );
        angles.pitch = Math.Clamp( angles.pitch, _deployAngles.pitch - BipodPitch, _deployAngles.pitch + BipodPitch );
        controller.EyeAngles = angles;
    }

    // --- Variable zoom ---

    CwAttachmentConfig GetScope() => FindEquipped( x => x.Magnification > 1f );

    /// <summary>What the mounted scope magnifies right now, 1 without one.</summary>
    public float ScopeZoom
    {
        get
        {
            var scope = GetScope();
            if ( scope == null ) return 1f;
            return scope.MinMagnification > 0f && _zoomFor == scope.Id ? _zoom : scope.Magnification;
        }
    }

    void UpdateScopeZoom()
    {
        var scope = GetScope();
        if ( scope == null || scope.MinMagnification <= 0f ) return;
        if ( _zoomFor != scope.Id )
        {
            _zoomFor = scope.Id;
            _zoom = scope.Magnification;
        }

        if ( !IsAiming || IsHighReady ) return;
        float steps = (CwBinds.Pressed( CwBinds.ZoomIn ) ? 1f : 0f) - (CwBinds.Pressed( CwBinds.ZoomOut ) ? 1f : 0f);
        if ( steps == 0f ) return;
        float wheel = MathF.Abs( Input.MouseWheel.y );
        _zoom = Math.Clamp( _zoom * MathF.Pow( 1.2f, wheel > 0f ? steps * wheel : steps ), scope.MinMagnification, scope.Magnification );
        // or the wheel would also change weapon
        Input.MouseWheel = default;
        Input.ReleaseAction( "SlotNext" );
        Input.ReleaseAction( "SlotPrev" );
    }

    // --- Reload (30+1 tactical vs empty + multi-stage reload foley) ---

    public override void Reload()
    {
        if ( IsProxy || IsBusy || IsFireBlocked() ) return;
        if ( LauncherActive )
        {
            ReloadLauncher();
            return;
        }

        var cfg = Config;
        if ( cfg == null ) return;

        var stats = ComputeEffectiveStats();
        bool full = ShotsInMagazine >= stats.MagSize && (!cfg.Chamberable || HasChamberedRound);
        if ( full || ReserveAmmo <= 0 ) return;

        _reloadIsEmpty = !HasAnyAmmo;
        RpcStartReload();
        if ( cfg.ShellReload )
        {
            _shellStage = CwShellStage.Insert;
            _shellStop = _shellLoaded = false;
            _shellNextTime = Time.Now + cfg.ReloadStartTime / ReloadRate( cfg );
            _burstActive = false;
            IsAiming = false;
            PlayViewModelAnim( cfg.AnimReloadStart, looping: false, ReloadRate( cfg ) );
            return;
        }

        // The empty reload has the slide held back already
        _boltOffset = Vector3.Zero;
        float dur = _reloadIsEmpty ? stats.ReloadEmpty : stats.ReloadTac;
        _reloadStartTime = Time.Now;
        _reloadFinishTime = Time.Now + dur;
        _reloadSoundStage = 0;
        _burstActive = false;
        IsAiming = false;

        RpcBodyGesture( "b_reload" );
        if ( cfg.ReloadEjectTime > 0f ) RpcDropCasings( stats.MagSize - ShotsInMagazine, cfg.ReloadEjectTime / ReloadRate( cfg ), false );

        string anim = _reloadIsEmpty && !string.IsNullOrEmpty( cfg.AnimReloadEmpty )
            ? cfg.AnimReloadEmpty
            : cfg.AnimReload;
        if ( !string.IsNullOrEmpty( anim ) )
        {
            PlayViewModelAnim( anim, looping: false, ReloadRate( cfg ) );
            // Not before the hands are back on the gun
            _reloadFinishTime = MathF.Max( _reloadFinishTime, Time.Now + ViewModelAnimSeconds() );
        }

        // Fallback if no staged sounds are configured
        if ( _animSounds == null && string.IsNullOrEmpty( cfg.MagOutSound ) && string.IsNullOrEmpty( cfg.MagInSound ) )
            PlayHeld( cfg.ReloadSound );
    }

    void UpdateReloadTimer()
    {
        if ( _reloadFinishTime <= 0f ) return;

        var cfg = Config;
        float total = MathF.Max( 0.2f, _reloadFinishTime - _reloadStartTime );
        float progress = (Time.Now - _reloadStartTime) / total;

        if ( cfg != null && _animSounds == null )
        {
            if ( _reloadSoundStage == 0 && progress >= 0.16f )
            {
                _reloadSoundStage = 1;
                PlayHeld( cfg.MagOutSound );
            }
            if ( _reloadSoundStage == 1 && progress >= 0.54f )
            {
                _reloadSoundStage = 2;
                PlayHeld( !string.IsNullOrEmpty( cfg.MagInSound ) ? cfg.MagInSound : cfg.ReloadSound );
            }
            if ( _reloadSoundStage == 2 && progress >= 0.80f )
            {
                _reloadSoundStage = 3;
                if ( _reloadIsEmpty ) PlayHeld( cfg.BoltSound );
            }
        }

        if ( Time.Now < _reloadFinishTime ) return;

        _reloadFinishTime = 0f;
        if ( cfg == null ) return;

        FinishReload( cfg, _reloadIsEmpty );
        _lastLoad = ++AmmoAction;
        RpcFinishReload( AmmoAction );
    }

    void UpdateShellReload()
    {
        if ( _shellStage == CwShellStage.None || IsProxy ) return;

        var cfg = Config;
        if ( cfg == null )
        {
            _shellStage = CwShellStage.None;
            return;
        }

        // Fire stops loading after the shell in hand
        if ( _shellStage == CwShellStage.Insert && IsMine && Input.Pressed( "attack1" ) ) _shellStop = true;

        if ( Time.Now < _shellNextTime ) return;

        if ( _shellStage == CwShellStage.Insert && _shellStop && _shellLoaded ) _shellStage = CwShellStage.Finish;
        if ( _shellStage == CwShellStage.Insert )
        {
            _shellLoaded = true;
            LoadShell();
            _lastLoad = ++AmmoAction;
            RpcLoadShell( AmmoAction );
            _shellNextTime = Time.Now + cfg.InsertShellTime / ReloadRate( cfg );
            PlayViewModelAnim( cfg.AnimInsert, looping: false, ReloadRate( cfg ) );
            RpcBodyGesture( "b_reload" );
            if ( ShotsInMagazine >= ComputeEffectiveStats().MagSize || ReserveAmmo <= 0 )
                _shellStage = CwShellStage.Finish;
            return;
        }

        // Only a gun that was empty needs the action worked at the end
        if ( _shellStage == CwShellStage.Finish && _reloadIsEmpty )
        {
            _shellStage = CwShellStage.Pump;
            _shellNextTime = Time.Now + cfg.ReloadFinishTime / ReloadRate( cfg );
            PlayViewModelAnim( cfg.AnimReloadEnd, looping: false, ReloadRate( cfg ) );
            return;
        }

        if ( _shellStage == CwShellStage.Finish ) PlayViewModelAnim( cfg.AnimIdle, looping: true );
        _shellStage = CwShellStage.None;
        FinishReload( cfg, _reloadIsEmpty );
        _lastLoad = ++AmmoAction;
        RpcFinishReload( AmmoAction );
    }

    // --- The game's ammo HUD and hotbar ---
    // SCW's counts are the only ones. The game gets a copy, and its own reload, dry fire and weapon switch stay out of it.

    public override bool CanReload() => false;
    public override void DryFire() { }
    // Never the gun in hand, or the game would switch away from it when it runs dry
    public override bool ShouldAvoid => !IsActive && UsesAmmo && !HasAnyAmmo && ReserveAmmo <= 0;

    protected override int GetReserveAmmo( BaseAmmoResource type )
    {
        if ( LauncherActive ) return LauncherGrenades - (LauncherLoaded ? 1 : 0);
        // A thrown grenade has no magazine on the game's HUD, so the one in hand counts too
        return Config is { IsProjectile: true } ? ShotsInMagazine + ReserveAmmo : ReserveAmmo;
    }

    void MirrorAmmo()
    {
        var cfg = Config;
        if ( IsProxy || cfg == null ) return;

        UsesAmmo = cfg.Category != "Melee";
        if ( LauncherActive )
        {
            ClipMaxSize = 1;
            Clip1 = LauncherLoaded ? 1 : 0;
        }
        else Clip1 = ShotsInMagazine + (HasChamberedRound ? 1 : 0);
    }

    // --- Spread, ADS FOV, blends & wall clearance ---

    void UpdateEffectiveAimState()
    {
        var stats = ComputeEffectiveStats();
        if ( stats.AdsFov > 0f )
            AimFovScale = IsHighReady || LauncherActive ? 1f : Math.Clamp( stats.AdsFov / 90f, 0.16f, 1.0f );
        // Every SCW prefab has the 0.15 seconds
        AimFovTransitionTime = 0.15f / stats.AimSpeed;
        if ( stats.MagSize > 0 )
            ClipMaxSize = stats.MagSize;
    }

    bool LowersForSprint => IsGun && CwServerRules.IsOn( CwServerRules.SprintLowers );

    /// <summary>Sprinting, or the gun is still coming back up: no firing or aiming.</summary>
    bool SprintBlocks => LowersForSprint && (_sprinting || Time.Now < _raisedAt);

    /// <summary>Down at the holder's side for a sprint, for everyone who sees it.</summary>
    [Sync]
    public bool GunIsLowered { get; set; }

    // CW 2.0's CW_RUNNING: only on the ground, so a jump raises the gun
    void UpdateSprint()
    {
        if ( IsProxy ) return;
        _sprinting = Owner?.Controller is { IsOnGround: true } c && IsRunHeld() && GetHolderHorizontalSpeed() > CwHitCheck.SprintSpeed( c );
        // A reload has the gun up already
        if ( _sprinting && !IsCwReloading ) _raisedAt = Time.Now + 0.3f;
        GunIsLowered = _sprinting && LowersForSprint && !IsCwReloading && !Shared.MenuIsOpen;
    }

    void UpdateBlendsAndRecoil()
    {
        float targetCust = (Shared.MenuIsOpen && Shared.MenuTargetWeapon == this) ? 1f : 0f;
        _customizeBlend = _customizeBlend.LerpTo( targetCust, MathF.Min( 1f, Time.Delta * 10f ) );

        bool wantsSprint = !IsProxy
            && _sprinting
            && !IsAiming
            && !IsCwReloading
            && !Shared.MenuIsOpen
            && (Time.Now - _lastShotTime > 0.25f);
        _sprintBlend = _sprintBlend.LerpTo( wantsSprint ? 1f : 0f, MathF.Min( 1f, Time.Delta * 9f ) );

        _readyBlend = _readyBlend.LerpTo( IsHighReady ? 1f : 0f, MathF.Min( 1f, Time.Delta * 12f ) );
        _bipodBlend = _bipodBlend.LerpTo( BipodDeployed ? 1f : 0f, MathF.Min( 1f, Time.Delta * 12f ) );
        UpdateKick();
        UpdateViewPunch();
        LimitBipodView();
    }

    // CW 2.0's restoreLuaViewmodelRecoil, which swings the gun a little past its rest before it settles
    void UpdateKick()
    {
        float left = MathF.Min( Time.Delta, 0.1f );
        _kickIntensity = MathF.Max( 0f, _kickIntensity - left * 10f * _kickLowerSpeed );
        _kickLowerSpeed = MathF.Min( 1f, _kickLowerSpeed + left * 2f );

        var cfg = Config;
        bool open = cfg != null && cfg.BoltHoldsOpen && !IsCwReloading && !HasAnyAmmo;
        if ( open ) _boltOffset = cfg.BoltOffset;
        else if ( cfg != null ) _boltOffset = Vector3.Lerp( _boltOffset, Vector3.Zero, _boltOffset.Length < 0.001f ? 1f : MathF.Min( 1f, left * cfg.BoltReturnSpeed / _boltOffset.Length ) );

        while ( left > 0f )
        {
            float step = MathF.Min( left, 0.01f );
            left -= step;
            _recoilRestoreSpeed = MathF.Min( 10f, _recoilRestoreSpeed + step * 10f );
            float trail = 1f - MathF.Exp( -step * _recoilRestoreSpeed * 0.9f );
            float follow = 1f - MathF.Exp( -step * _recoilRestoreSpeed );
            _recoilTrailPos = Vector3.Lerp( _recoilTrailPos, _recoilKickPos, trail );
            _recoilTrailAng = LerpAngles( _recoilTrailAng, _recoilKickAng, trail );
            _recoilKickPos = Vector3.Lerp( _recoilKickPos, _recoilKickPos - _recoilTrailPos, follow );
            _recoilKickAng = LerpAngles( _recoilKickAng, _recoilKickAng - _recoilTrailAng, follow );
        }
    }

    // Source's punch spring. It moves the real aim, so the shots go where the sights point.
    void UpdateViewPunch()
    {
        var controller = Owner?.Controller;
        if ( IsProxy || controller == null || (_punch == 0f && _punchVelocity == 0f) ) return;

        float before = _punch;
        float left = MathF.Min( Time.Delta, 0.1f );
        while ( left > 0f )
        {
            float step = MathF.Min( left, 0.01f );
            left -= step;
            _punch += _punchVelocity * step;
            _punchVelocity = _punchVelocity * (1f - 9f * step) - _punch * 65f * step;
        }
        if ( MathF.Abs( _punch ) < 0.001f && MathF.Abs( _punchVelocity ) < 0.01f )
        {
            _punch = 0f;
            _punchVelocity = 0f;
        }

        var angles = controller.EyeAngles;
        angles.pitch += _punch - before;
        controller.EyeAngles = angles;
    }

    float SpreadNow( CwEffectiveStats stats, CwWeaponConfig cfg )
    {
        // Always aims. SpreadScale is the NPC's skill, as with Sandbox's guns.
        if ( HeldByNpc ) return (stats.SpreadAim + _spreadIncrease) * SpreadScale;

        float spread = IsAiming || BipodDeployed ? stats.SpreadAim : stats.SpreadHip;
        // CW 2.0: high ready is 40% of the way to aimed, 60% with a laser
        if ( IsHighReady ) spread = MathX.Lerp( stats.SpreadHip, stats.SpreadAim, stats.HasLaser ? 0.6f : 0.4f );
        spread += GetHolderHorizontalSpeed() * cfg.VelocitySpreadSensitivity * stats.MoveSpread;
        return spread * FirstShots( stats ) + _spreadIncrease;
    }

    // The first shot after a pause goes where you aim, or half as wide as usual from the hip. The gun's own spread is all there after five.
    float FirstShots( CwEffectiveStats stats )
    {
        // Shotguns keep their pattern, and nobody shoots straight in mid-air
        if ( stats.Pellets > 1 || stats.SpreadPerShot <= 0f || Owner?.Controller is not { IsOnGround: true } ) return 1f;
        float fired = Math.Clamp( _spreadIncrease / (stats.SpreadPerShot * 5f), 0f, 1f );
        return (IsAiming && !IsHighReady) || BipodDeployed ? fired : 0.5f + 0.5f * fired;
    }

    void UpdateSpreadRecovery()
    {
        var cfg = Config;
        if ( cfg == null ) return;

        // CW 2.0's SpreadCooldown: without the wait a gun recovers more between two quick shots than each one adds
        if ( _spreadIncrease > 0f && Time.Now - _lastShotTime > 0.2f )
            _spreadIncrease = MathF.Max( 0f, _spreadIncrease - cfg.SpreadRecoveryPerSecond * Time.Delta );

        CurrentSpreadDegrees = SpreadNow( ComputeEffectiveStats(), cfg );
    }

    void UpdateWallClearance()
    {
        var controller = Owner?.Controller;
        if ( controller == null || !CwServerRules.IsOn( CwServerRules.NearWalls ) )
        {
            _wallPullbackOffset = Vector3.Zero;
            _wallTooClose = false;
            return;
        }

        var eyePos = controller.EyePosition;
        var eyeDir = controller.EyeAngles.ToRotation().Forward;

        var tr = Scene.Trace.Ray( eyePos, eyePos + eyeDir * WallClearanceDistance )
            .IgnoreGameObjectHierarchy( Owner.GameObject )
            .WithoutTags( "trigger", "playerclip" )
            .Run();

        // People do not lower the gun. A few units more to raise it again, so it does not flicker at the limit.
        float room = (IsPistol ? 21f : 27f) + (_wallTooClose ? 3f : 0f);
        _wallTooClose = !BipodDeployed && tr.Distance < room && CwCover.IsCover( tr );

        float targetPullback = tr.Hit ? MathF.Min( 5.5f, (WallClearanceDistance - tr.Distance) * 0.25f ) : 0f;
        var targetOffset = new Vector3( -targetPullback, 0f, 0f );
        _wallPullbackOffset = Vector3.Lerp( _wallPullbackOffset, targetOffset, MathF.Min( 1f, Time.Delta * 18f ) );
    }

    // --- RPCs (Fire mode, attachments, laser) ---

    /// <summary>In an RPC: whether whoever holds the gun sent it. For a gun nobody holds, that is the host.</summary>
    protected bool CalledByOwner => Rpc.Caller == null || (Network.Owner == null ? Rpc.Caller.IsHost : Rpc.Caller == Network.Owner);

    [Rpc.Host]
    void RpcCycleFireMode()
    {
        if ( !CalledByOwner ) return;

        var cfg = Config;
        if ( cfg == null || cfg.FireModes.Count == 0 ) return;

        int idx = cfg.FireModes.IndexOf( ActiveFireMode );
        ActiveFireMode = cfg.FireModes[(idx + 1) % cfg.FireModes.Count];
        _burstActive = false;
    }

    [Rpc.Host]
    void RpcToggleLaser()
    {
        if ( CalledByOwner ) LaserOn = !LaserOn;
    }

    string _laserSent;

    // The colour is this player's choice per laser; the weapon only syncs the fitted one
    void ApplyLaserColor()
    {
        var laser = FindEquipped( x => x.HasLaser );
        if ( laser == null ) return;
        int color = CwPreferences.LaserFor( laser.Id );
        var key = $"{laser.Id}:{color}";
        if ( key == _laserSent ) return;
        _laserSent = key;
        ServerSetLaserColor( color );
    }

    [Rpc.Host]
    public void ServerSetLaserColor( int index )
    {
        if ( !CalledByOwner ) return;
        LaserColor = Math.Clamp( index, 0, LaserColors.Count - 1 );
    }

    [Rpc.Host]
    public void ServerToggleAttachment( string attachmentId )
    {
        if ( !CalledByOwner || !HostToggle( attachmentId ) ) return;
        FitMagazine();
        BroadcastAttachmentSound( EquippedAttachments.Contains( attachmentId ) );
    }

    /// <summary>Puts exactly these attachments on the gun, with one sound for all of them. Those it can't have are left out.</summary>
    [Rpc.Host]
    public void ServerSetAttachments( string[] attachmentIds )
    {
        var cfg = Config;
        if ( !CalledByOwner || cfg == null || attachmentIds == null ) return;

        var before = EquippedAttachments.ToArray();
        // A gun's built-in parts, such as the L115's own scope, are not in the allowed list and stay
        TakeOff( id => cfg.AllowedAttachmentIds.Contains( id ) && !attachmentIds.Contains( id ) );
        // Those that need another part come last
        foreach ( var id in cfg.AllowedAttachmentIds.Where( x => attachmentIds.Contains( x ) ).OrderBy( x => cfg.Requires.ContainsKey( x ) ) )
            if ( !EquippedAttachments.Contains( id ) ) HostToggle( id );
        TakeOff( id => !HasRequired( cfg, id ) );
        FitMagazine();

        bool added = EquippedAttachments.Any( x => !before.Contains( x ) );
        if ( added || before.Any( x => !EquippedAttachments.Contains( x ) ) ) BroadcastAttachmentSound( added );
    }

    /// <summary>Host: puts one attachment on or takes it off, without a sound.</summary>
    /// <returns>False if nothing changed, because the gun or the server does not allow it.</returns>
    // Public, because a script cannot call it on a subclass otherwise
    public bool HostToggle( string attachmentId )
    {
        var cfg = Config;
        if ( cfg == null || string.IsNullOrEmpty( attachmentId ) ) return false;
        if ( !cfg.AllowedAttachmentIds.Contains( attachmentId ) ) return false;

        var att = CwRegistry.GetAttachment( attachmentId );
        if ( att == null || !CwServerRules.AllowsAttachment( att ) || !CwAttachmentLocks.AllowsOn( this, att.Id ) ) return false;

        if ( !EquippedAttachments.Contains( attachmentId ) && !HasRequired( cfg, attachmentId ) ) return false;

        TakeOff( id => id != attachmentId && (CwRegistry.GetAttachment( id )?.Slot == att.Slot || cfg.Clash( id, attachmentId )) );

        if ( !EquippedAttachments.Remove( attachmentId ) ) EquippedAttachments.Add( attachmentId );

        // What hung on the part just removed or replaced
        TakeOff( id => !HasRequired( cfg, id ) );
        return true;
    }

    public bool HasRequired( CwWeaponConfig cfg, string id )
        => !cfg.Requires.TryGetValue( id, out var any ) || any.Any( x => EquippedAttachments.Contains( x ) );

    /// <summary>Host: takes off every attachment this is true for. Call <see cref="FitMagazine"/> once all changes are made.</summary>
    public void TakeOff( Func<string, bool> unwanted )
    {
        for ( int i = EquippedAttachments.Count - 1; i >= 0; i-- )
            if ( unwanted( EquippedAttachments[i] ) ) EquippedAttachments.RemoveAt( i );
    }

    /// <summary>Host: drops the rounds that a smaller magazine has no room for.</summary>
    public void FitMagazine()
    {
        int size = ComputeEffectiveStats().MagSize;
        if ( ShotsInMagazine <= size ) return;
        ShotsInMagazine = size;
        SendAmmo();
    }

    [Rpc.Broadcast]
    void BroadcastAttachmentSound( bool attached )
    {
        if ( Rpc.Caller != null && !Rpc.Caller.IsHost ) return;
        PlayHeld( attached ? AttachSoundPath : DetachSoundPath );
    }

    void ToggleCustomizationMenu()
    {
        if ( Shared.MenuIsOpen ) CwCustomizationMenu.Close();
        else if ( !IsBusy && !BipodDeployed ) CwCustomizationMenu.Open( this );
    }

    // --- ViewModel sequence playback & automatic return to Idle ---

    protected SkinnedModelRenderer GetVmRenderer()
        => ViewModel.IsValid() ? ViewModel.Components.Get<SkinnedModelRenderer>( FindMode.EverythingInSelfAndDescendants ) : null;

    SkinnedModelRenderer GetWmRenderer()
        => WorldModel.IsValid() ? WorldModel.Components.Get<SkinnedModelRenderer>( FindMode.EverythingInSelfAndDescendants ) : null;

    /// <summary>The host's figure for this gun's weight; the owner's controller moves the player, so the owner applies it.</summary>
    [Sync( SyncFlags.FromHost )]
    public float HostSpeedDec { get; set; }

    bool _movesHolder;

    void RestoreMovement()
    {
        if ( _movesHolder && !IsProxy ) Movement.Restore( Owner?.Controller );
        _movesHolder = false;
    }

    bool IsRunHeld() => Owner?.Controller is { } c && c.RunByDefault != Input.Down( c.AltMoveButton );

    float ReloadRate( CwWeaponConfig cfg ) => cfg.ReloadSpeed * ComputeEffectiveStats().ReloadSpeed;

    protected void PlayViewModelAnim( string seqName, bool looping, float speed = 1f )
    {
        if ( string.IsNullOrEmpty( seqName ) ) return;

        _animSounds = null;
        Config?.AnimSounds.TryGetValue( seqName, out _animSounds );
        _animSoundIndex = 0;
        _animSoundStart = Time.Now;
        _animSoundSpeed = speed;

        var smr = GetVmRenderer();
        if ( !smr.IsValid() || !smr.Active ) return;

        smr.UseAnimGraph = false;
        smr.PlaybackRate = speed;
        smr.Sequence.Blending = looping;
        smr.Sequence.Name = seqName;
        smr.Sequence.Looping = looping;
        smr.Sequence.Time = 0f;
    }

    /// <summary>How long the animation that just started takes at its speed.</summary>
    float ViewModelAnimSeconds()
    {
        var smr = GetVmRenderer();
        return smr.IsValid() && smr.Active ? smr.Sequence.Duration / MathF.Max( 0.1f, smr.PlaybackRate ) : 0f;
    }

    /// <summary>Slides the bolt back by what is left of the last shot, on top of the animation. Call after every other bone override was cleared.</summary>
    protected void ApplyBoltOffset( SkinnedModelRenderer smr )
    {
        var cfg = Config;
        if ( cfg == null || string.IsNullOrEmpty( cfg.BoltBone ) ) return;
        var bone = smr.Model.Bones.GetBone( cfg.BoltBone );
        if ( bone == null || !smr.TryGetBoneTransformAnimation( cfg.BoltBone, out var world ) || !smr.TryGetBoneTransformAnimation( cfg.BodyBone, out var body ) ) return;

        if ( _boltRest == null )
        {
            // Late enough that nothing is still blending into the idle pose
            if ( smr.Sequence.Looping && Time.Now - _animSoundStart > 0.4f && _boltOffset.IsNearZeroLength ) _boltRest = body.ToLocal( world );
            else return;
        }
        if ( !BoltIsMoving ) return;

        var rest = body.ToWorld( _boltRest.Value );
        // Along the barrel. BoltOffset's own direction is in Source's axes, which some converted models have turned.
        var forward = body.Rotation * cfg.GunFrame.ToRotation() * Vector3.Forward;
        // The firing animation may move it too, so only what is missing
        float missing = _boltOffset.Length + Vector3.Dot( world.Position - rest.Position, forward );
        if ( HoldsBoltShut ) world = rest;
        else if ( missing > 0f ) world.Position -= forward * missing;
        smr.SceneModel?.SetBoneOverride( bone.Index, smr.SceneModel.Transform.ToLocal( world ) );
    }

    protected bool BoltIsMoving => !_boltOffset.IsNearZeroLength || HoldsBoltShut;

    // Some guns only have the empty reload, whose slide starts locked back
    bool HoldsBoltShut => IsPistol && !_reloadIsEmpty && Time.Now < _reloadFinishTime && Config is { ShellReload: false } cfg && cfg.AnimReload == cfg.AnimReloadEmpty;

    void UpdateAnimSounds()
    {
        if ( _animSounds == null ) return;

        float time = (Time.Now - _animSoundStart) * _animSoundSpeed;
        while ( _animSoundIndex < _animSounds.Count && _animSounds[_animSoundIndex].Time <= time )
        {
            PlayHeld( _animSounds[_animSoundIndex].Sound );
            _animSoundIndex++;
        }
    }

    void UpdateViewModelSequenceIdleReturn()
    {
        if ( IsProxy ) return;
        var cfg = Config;
        // Between two shells, with the pin pulled or after throwing the grenade, it would flash back to idle
        if ( cfg == null || string.IsNullOrEmpty( cfg.AnimIdle ) || _shellStage != CwShellStage.None || _grenadePendingThrow || (cfg.IsProjectile && ShotsInMagazine == 0) ) return;

        var smr = GetVmRenderer();
        if ( !smr.IsValid() || !smr.Active ) return;

        if ( smr.Sequence.Looping || smr.Sequence.Duration <= 0.01f || smr.Sequence.Time < smr.Sequence.Duration - 0.02f ) return;
        if ( !string.Equals( smr.Sequence.Name, cfg.AnimIdle, StringComparison.OrdinalIgnoreCase ) )
            PlayViewModelAnim( cfg.AnimIdle, looping: true );
    }

    // --- Visual attachments on ViewModel + WorldModel + BodyGroups ---

    string AttachmentSignature => $"{string.Join( "|", EquippedAttachments )}:{BipodDeployed}";

    void SyncVisualAttachments()
    {
        var cfg = Config;
        if ( cfg == null ) return;

        var sig = AttachmentSignature;
        if ( !IsProxy && ViewModel.IsValid() )
        {
            var vmSig = $"{ViewModel.Id}:{sig}";
            if ( vmSig != _lastVmAttachmentSig )
            {
                RebuildVmAttachments( cfg );
                // Clearing the old ones resets this. Nothing built means the model was not ready, so try again.
                if ( _vmAttachments.Count > 0 ) _lastVmAttachmentSig = vmSig;
            }
        }

        if ( WorldModel.IsValid() )
        {
            var wmSig = $"{WorldModel.Id}:{sig}";
            if ( wmSig != _lastWmAttachmentSig )
            {
                RebuildWmAttachments( cfg );
                if ( GetWmRenderer().IsValid() ) _lastWmAttachmentSig = wmSig;
            }
        }
    }

    void RebuildVmAttachments( CwWeaponConfig cfg )
    {
        ClearVmAttachments();

        var smr = GetVmRenderer();
        if ( !smr.IsValid() ) return;

        CwGunParts.SetBodyGroups( smr, this );

        VmGunFrame = CwGunParts.NewGunFrame( "cw_gun_frame", smr, cfg, ViewModel );
        _vmAttachments.Add( VmGunFrame );
        _vmMuzzleAnchor = CwGunParts.NewChild( "cw_muzzle_anchor", VmGunFrame, new Transform( cfg.BarrelMountPos ) );

        foreach ( var id in EquippedAttachments )
        {
            var att = CwRegistry.GetAttachment( id );
            if ( att == null ) continue;

            var part = CwGunParts.NewPart( "cw_att_", smr, VmGunFrame, cfg, att, true );
            if ( !string.IsNullOrEmpty( att.ReticleTexture ) )
            {
                VmOpticConfig = att;
                VmOptic = part?.GameObject ?? VmGunFrame;
            }
            if ( part == null ) continue;

            _vmAttachments.Add( part.GameObject.Parent );
            if ( BipodDeployed ) CwGunParts.SetGroups( part, att.DeployedBodyGroups );
            if ( att.HasLaser ) _vmLaser = part;
            if ( att.IsBipod ) _vmBipod = part;
            if ( !att.IsGrenadeLauncher ) continue;

            VmLauncher = part as SkinnedModelRenderer;
            // The M203's animations are turned against its bind pose, which the mounts were made for
            part.LocalPosition += part.LocalRotation * new Vector3( 4.231f, 3.979f, 0f ) * part.LocalScale.x;
            part.LocalRotation *= Rotation.FromYaw( -90f );
            PlayLauncherAnim( LauncherActive ? "idle2fire" : "idle" );
        }
    }

    void RebuildWmAttachments( CwWeaponConfig cfg )
    {
        ClearWmAttachments();

        var smr = GetWmRenderer();
        if ( !smr.IsValid() ) return;

        CwGunParts.SetBodyGroups( smr, this );
        if ( EquippedAttachments.Count == 0 ) return;

        _wmGunFrame = CwGunParts.NewGunFrame( "cw_wm_gun_frame", smr, cfg, smr.GameObject );
        _wmAttachments.Add( _wmGunFrame );

        foreach ( var id in EquippedAttachments )
        {
            var att = CwRegistry.GetAttachment( id );
            var part = att == null ? null : CwGunParts.NewPart( "cw_wm_att_", smr, _wmGunFrame, cfg, att, false );
            if ( part == null ) continue;

            _wmAttachments.Add( part.GameObject.Parent );
            if ( BipodDeployed ) CwGunParts.SetGroups( part, att.DeployedBodyGroups );
            if ( att.HasLaser ) _wmLaser = part;
        }
    }

    string _droppedSig;

    /// <summary>A loose gun shows the same parts as a held one: the prefab's own mask does not fit each model.</summary>
    void SyncDroppedModel()
    {
        if ( WorldModel.IsValid() || !DroppedGameObject.IsValid() || !DroppedGameObject.Enabled || Config == null ) return;
        var sig = AttachmentSignature;
        if ( sig == _droppedSig ) return;
        var smr = DroppedGameObject.GetComponentInChildren<SkinnedModelRenderer>();
        if ( !smr.IsValid() ) return;
        // Every part on, then each group is set to its own choice. A model without groups stays whole.
        smr.BodyGroups = ulong.MaxValue;
        CwGunParts.SetBodyGroups( smr, this );
        _droppedSig = sig;
    }

    void ClearVmAttachments()
    {
        DestroyAll( _vmAttachments );
        _vmMuzzleAnchor = null;
        _vmLaser = null;
        _vmBipod = null;
        VmGunFrame = null;
        VmOptic = null;
        VmLauncher = null;
        VmOpticConfig = null;
        _lastVmAttachmentSig = "";
    }

    void ClearWmAttachments()
    {
        DestroyAll( _wmAttachments );
        _wmLaser = null;
        _lastWmAttachmentSig = "";
    }

    static void DestroyAll( List<GameObject> objects )
    {
        foreach ( var go in objects )
            if ( go.IsValid() ) go.Destroy();
        objects.Clear();
    }

    // --- Laser ---

    void UpdateLaser()
    {
        var controller = Owner?.Controller;
        if ( controller == null )
        {
            _lights.Clear();
            return;
        }

        bool firstPerson = !IsProxy && !controller.ThirdPerson;
        var module = firstPerson ? _vmLaser : _wmLaser;
        if ( !module.IsValid() || !LaserOn || Shared.MenuIsOpen || (firstPerson && _quickVm.IsValid()) )
        {
            _lights.ClearLaser();
            return;
        }

        // Along the barrel: when the gun turns, so does the laser
        var aim = firstPerson ? GunAim() : _wmGunFrame.IsValid() ? _wmGunFrame.WorldRotation : controller.EyeAngles.ToRotation();
        var color = LaserColors[Math.Clamp( LaserColor, 0, LaserColors.Count - 1 )].Color;
        _lights.UpdateLaser( controller, module, aim, color, firstPerson && IsAiming ? MathF.Max( 1f, ScopeZoom ) : 1f );
    }

    /// <summary>Where the first-person gun really points.</summary>
    protected virtual Rotation GunAim() => Owner.Controller.EyeAngles.ToRotation();

    // --- Helpers ---

    /// <summary>A gunshot: your own at once, someone else's when its sound gets here.</summary>
    void PlayShot( string sound )
    {
        if ( IsMine ) PlayHeld( sound );
        else CwBullets.HearShot( Scene, sound, Owner?.Controller != null ? Owner.Controller.EyePosition : GetVisualMuzzle( WorldPosition ) );
    }

    /// <summary>Plays a sound, if there is one, that moves with whoever holds the gun.</summary>
    public void PlayHeld( string sound )
    {
        if ( string.IsNullOrEmpty( sound ) ) return;
        var holder = Owner?.GameObject ?? AimIgnoreRoot;
        var handle = Sound.Play( sound, holder.WorldPosition );
        if ( handle == null ) return;
        // Your own gun stays on the camera. A height above the feet is only right until you crouch or stand up.
        if ( !IsProxy && Owner.IsValid() && Scene.Camera.IsValid() )
        {
            handle.Parent = Scene.Camera.GameObject;
            handle.LocalTransform = new Transform( Vector3.Zero );
            handle.FollowParent = true;
            // No direction at all: the camera moves after the sound does, which would make it jump around your head
            handle.SpacialBlend = 0f;
            return;
        }
        handle.Parent = holder;
        // Just below the eyes, crouched too
        float height = Owner?.Controller != null ? Owner.Controller.EyePosition.z - holder.WorldPosition.z : 64f;
        handle.LocalTransform = new Transform( Vector3.Up * (height - 8f) );
        handle.FollowParent = true;
    }

    void ApplyLookSensitivity( float value )
    {
        if ( !IsProxy && Owner?.Controller != null ) Owner.Controller.LookSensitivity = value;
    }

    void KeepReserveFull()
    {
        var cfg = Config;
        if ( (IsProxy && !Networking.IsHost) || cfg == null || cfg.IsProjectile || !(HeldByNpc || CwServerRules.IsOn( CwServerRules.InfiniteReserve )) ) return;
        ReserveAmmo = Math.Max( ReserveAmmo, Math.Max( CwServerRules.SpareAtSpawn( cfg ), ComputeEffectiveStats().MagSize ) );
    }

    protected bool IsFireBlocked()
        => Shared.ExternalFireBlockPredicate != null && Shared.ExternalFireBlockPredicate( Owner?.GameObject ?? GameObject );

    public bool HasAnyAmmo => ShotsInMagazine > 0 || HasChamberedRound;

    float GetHolderHorizontalSpeed()
        => Owner?.Controller?.Velocity.WithZ( 0f ).Length ?? 0f;

    /// <summary>One pellet of a round, evenly filled pattern. Turn is random per shot, so no two patterns are alike.</summary>
    public static Vector3 PelletDirection( Vector3 dir, float degrees, int index, int count, float turn, Random random )
    {
        // The golden angle never lines pellets up, and the square root keeps the middle from getting most of them
        float angle = turn + index * 2.39996f;
        float radius = degrees * MathF.Sqrt( (index + random.NextSingle()) / count );
        return (Rotation.LookAt( dir ) * Rotation.FromYaw( MathF.Cos( angle ) * radius ) * Rotation.FromPitch( MathF.Sin( angle ) * radius )).Forward;
    }

    public static Vector3 ApplySpread( Vector3 dir, float degrees, Random random = null )
    {
        if ( degrees <= 0.001f ) return dir;

        random ??= Random.Shared;
        float yaw = (random.NextSingle() - 0.5f) * 2f * degrees;
        float pitch = (random.NextSingle() - 0.5f) * 2f * degrees;
        return (Rotation.LookAt( dir ) * Rotation.FromYaw( yaw ) * Rotation.FromPitch( pitch )).Forward;
    }
}
