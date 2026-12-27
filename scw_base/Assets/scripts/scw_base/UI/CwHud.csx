using System;
using Sandbox.UI;

/// <summary>How a game that uses SCW adjusts the HUD.</summary>
public sealed class CwHudState
{
    /// <summary>A game with its own health system sets this; below zero shows none. Health then stays on screen without an SCW weapon out.</summary>
    public Func<float> HealthSource;
    public bool Hidden;
}

/// <summary>Ammo, health, crosshair and short messages about what the weapon is doing.</summary>
public sealed class CwHud : PanelComponent
{
    private const float ToastSeconds = 1.5f;
    private const float TagSeconds = 3f;
    private const float ModeFlashSeconds = 1.2f;
    private const float BeatWidth = 140f;
    private const int PiecesPerArc = 6;
    private const float ArcDegrees = 57f;

    public static readonly CwHudState Shared = new();

    private Panel _ringDot, _health, _trace, _flat, _tag, _bar, _barFill, _cross, _action, _rested;
    private Label _healthText, _title, _reserve, _mag, _mode, _actionText;
    private Panel _hitmarker;
    private readonly List<Panel> _ticks = new();
    private readonly List<Panel> _ring = new();
    private readonly List<Panel> _marks = new();
    private Panel _ranges, _stem;
    private static readonly int[] RangeMetres = { 25, 50, 100, 150, 200 };

    private CwWeaponBase _watched;
    private bool _laser, _bipod, _highReady;
    private int _attachments;
    private float _toastUntil, _hitUntil;
    private string _toastText;
    private bool _hitHead;
    private Action<bool> _onHit;

    private CwWeaponBase _tagged;
    private CwFireMode _taggedMode;
    private bool _taggedLauncher;
    private int _taggedReserve;
    private float _tagUntil, _modeUntil, _beat;

    /// <summary>Adds the HUD (and the customization menu, if the scene has none) on this machine.</summary>
    public static void Ensure( Scene scene )
    {
        if ( scene.GetAllComponents<CwHud>().Any() ) return;

        var go = NewScreen( scene, "SCW HUD" );
        go.AddComponent<CwFlashOverlay>();
        go.AddComponent<CwHud>();
        if ( !scene.GetAllComponents<CwCustomizationMenu>().Any() ) go.AddComponent<CwCustomizationMenu>();
    }

    /// <summary>An object for a HUD that only this machine has.</summary>
    public static GameObject NewScreen( Scene scene, string name )
    {
        var go = scene.CreateObject();
        go.Name = name;
        go.NetworkMode = NetworkMode.Never;
        go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
        go.AddComponent<ScreenPanel>();
        return go;
    }

    private static CwWeaponBase HeldWeapon()
    {
        var weapon = CwWeaponBase.Shared.LocalActiveWeapon;
        return weapon.IsValid() && weapon.Config != null ? weapon : null;
    }

    protected override void OnStart()
    {
        _onHit = head =>
        {
            _hitHead = head;
            _hitUntil = Time.Now + 0.15f;
        };
        CwWeaponBase.Shared.HitmarkerListeners.Add( _onHit );
    }

    protected override void OnDestroy() => CwWeaponBase.Shared.HitmarkerListeners.Remove( _onHit );

    protected override void OnUpdate()
    {
        if ( Panel == null ) return;
        if ( _health == null ) Build();

        Panel.Style.Opacity = 1f - CwGrenadeEffects.FlashAmount();

        var weapon = HeldWeapon();
        bool menu = CwWeaponBase.Shared.MenuIsOpen;
        bool show = !Shared.Hidden && !menu;
        bool full = show && CwPreferences.HudShown();

        // A game that feeds its health in has no other place to show it
        UpdateHealth( (full || (show && Shared.HealthSource != null)) && CwPreferences.IsOn( "hudhealth" ), weapon );
        UpdateTag( full && CwPreferences.IsOn( "hudammo" ), weapon );
        bool launcher = show && weapon != null && weapon.IsAiming && weapon.LauncherActive;
        _ranges.SetClass( "hidden", !launcher );
        if ( launcher ) PlaceRanges();
        _cross.SetClass( "hidden", !show || !CwPreferences.IsOn( "crosshair" ) || launcher || weapon == null || weapon.GunIsLowered || (weapon.IsAiming && !weapon.IsHighReady) || weapon.Config.IsProjectile );
        _hitmarker.SetClass( "hidden", !show || !CwPreferences.IsOn( "hitmarker" ) || Time.Now > _hitUntil );
        _hitmarker.SetClass( "head", _hitHead );

        // Cover is steadying the gun
        _rested.SetClass( "show", full && weapon != null && weapon.IsRested );

        if ( weapon == null )
        {
            _watched = null;
            _action.SetClass( "show", false );
            return;
        }

        var stats = weapon.ComputeEffectiveStats();
        UpdateAmmo( weapon, stats );
        UpdateCrosshair( weapon );
        PlaceTag( weapon );
        UpdateAction( weapon, stats, full );
    }

    private void Build()
    {
        Panel.StyleSheet.Load( "/scripts/scw_base/UI/cw_hud.scss" );

        _health = Panel.AddChild<Panel>( "cw-holo cw-health" );
        var pulse = _health.AddChild<Panel>( "cw-pulse" );
        _trace = pulse.AddChild<Panel>( "cw-pulse-trace" );
        var points = new[] { new Vector2( 0, 24 ), new Vector2( 38, 24 ), new Vector2( 49, 3 ), new Vector2( 62, 45 ), new Vector2( 74, 13 ), new Vector2( 82, 24 ), new Vector2( BeatWidth, 24 ) };
        for ( int beat = 0; beat < 2; beat++ )
        {
            for ( int i = 1; i < points.Length; i++ )
            {
                var step = points[i] - points[i - 1];
                var segment = _trace.AddChild<Panel>( "cw-pulse-line" );
                segment.Style.Left = Length.Pixels( beat * BeatWidth + points[i - 1].x );
                segment.Style.Top = Length.Pixels( points[i - 1].y );
                segment.Style.Width = Length.Pixels( step.Length + 1f );
                segment.Style.Set( "transform", $"rotate( {MathF.Atan2( step.y, step.x ).RadianToDegree():0}deg )" );
            }
        }
        _flat = pulse.AddChild<Panel>( "cw-pulse-line cw-pulse-flat" );
        _healthText = _health.AddChild<Label>( "cw-health-value" );
        _health.AddChild<Label>( "cw-health-caption" ).Text = "CONDITION";

        // The tag hangs off the held gun by a leader line
        _tag = Panel.AddChild<Panel>( "cw-anchor" );
        _tag.AddChild<Panel>( "cw-leader-dot" );
        _tag.AddChild<Panel>( "cw-leader-slope" );
        _tag.AddChild<Panel>( "cw-leader-flat" );
        var box = _tag.AddChild<Panel>( "cw-holo cw-tag" );
        _title = box.AddChild<Label>( "cw-tag-title" );
        var row = box.AddChild<Panel>( "cw-tag-row" );
        _mag = row.AddChild<Label>( "cw-ammo-mag" );
        _reserve = row.AddChild<Label>( "cw-ammo-reserve" );
        _mode = row.AddChild<Label>( "cw-mode" );
        _bar = box.AddChild<Panel>( "cw-bar" );
        _barFill = _bar.AddChild<Panel>( "cw-bar-fill" );

        _cross = Panel.AddChild<Panel>( "cw-cross" );
        for ( int i = 0; i < 4; i++ ) _ticks.Add( _cross.AddChild<Panel>( i < 2 ? "cw-tick horizontal" : "cw-tick vertical" ) );
        for ( int i = 0; i < 4 * PiecesPerArc; i++ )
        {
            var piece = _cross.AddChild<Panel>( "cw-ring" );
            piece.Style.Set( "transform", $"rotate( {PieceDegrees( i ) + 90f:0}deg )" );
            _ring.Add( piece );
        }
        _ringDot = _cross.AddChild<Panel>( "cw-dot" );

        _ranges = Panel.AddChild<Panel>( "cw-ranges" );
        _stem = _ranges.AddChild<Panel>( "cw-range-stem" );
        foreach ( var metres in RangeMetres )
        {
            var mark = _ranges.AddChild<Panel>( "cw-range" );
            mark.AddChild<Label>( "cw-range-label" ).Text = $"{metres} m";
            _marks.Add( mark );
        }

        _rested = Panel.AddChild<Panel>( "cw-rested" );
        _rested.AddChild<IconPanel>().Text = "shield";

        _action = Panel.AddChild<Panel>( "cw-action" );
        _actionText = _action.AddChild<Label>( "cw-action-text" );

        _hitmarker = Panel.AddChild<Panel>( "cw-hitmarker" );
        foreach ( var corner in new[] { "up-left", "up-right", "down-left", "down-right" } ) _hitmarker.AddChild<Panel>( $"cw-hit {corner}" );
    }

    // Fades in when there is something to know and stays for at least TagSeconds
    private void UpdateTag( bool show, CwWeaponBase weapon )
    {
        if ( weapon != _tagged )
        {
            _tagUntil = 0f;
            _modeUntil = 0f;
        }
        else if ( weapon != null )
        {
            if ( weapon.ActiveFireMode != _taggedMode || weapon.LauncherActive != _taggedLauncher )
            {
                _modeUntil = Time.Now + ModeFlashSeconds;
                _tagUntil = Time.Now + TagSeconds;
            }
            // Rounds taken from an ammo box
            if ( weapon.ReserveAmmo > _taggedReserve ) _tagUntil = Time.Now + TagSeconds;
        }

        _tagged = weapon;
        if ( weapon != null )
        {
            _taggedMode = weapon.ActiveFireMode;
            _taggedLauncher = weapon.LauncherActive;
            _taggedReserve = weapon.ReserveAmmo;
            if ( WantsAmmo( weapon ) ) _tagUntil = MathF.Max( _tagUntil, Time.Now + TagSeconds );
        }

        _tag.SetClass( "show", show && weapon != null && weapon.Config?.Category != "Melee" && Time.Now < _tagUntil );
        _mode.SetClass( "changed", Time.Now < _modeUntil );
    }

    private static bool WantsAmmo( CwWeaponBase weapon )
    {
        if ( weapon.IsCwReloading || weapon.IsCheckingAmmo ) return true;
        if ( weapon.LauncherActive ) return !weapon.LauncherLoaded;
        if ( weapon.Config.IsProjectile ) return weapon.ShotsInMagazine + weapon.ReserveAmmo == 0;
        return !weapon.HasAnyAmmo;
    }

    private void UpdateHealth( bool show, CwWeaponBase weapon )
    {
        float health = -1f;
        if ( Shared.HealthSource != null ) health = Shared.HealthSource();
        else if ( weapon != null )
        {
            var player = Player.FindForConnection( Connection.Local );
            if ( player.IsValid() ) health = player.Health;
        }

        _health.SetClass( "hidden", !show || health < 0f );
        if ( health < 0f ) return;
        _healthText.Text = $"{MathF.Ceiling( health ):0}";
        _health.SetClass( "low", health <= 25f );

        // One beat scrolls past per heartbeat, faster the more hurt
        bool dead = health <= 0f;
        _trace.SetClass( "hidden", dead );
        _flat.SetClass( "hidden", !dead );
        _beat = (_beat + Time.Delta * MathX.Lerp( 2.8f, 1f, (health / 100f).Clamp( 0f, 1f ) )) % 1f;
        _trace.Style.Left = Length.Pixels( -_beat * BeatWidth );
    }

    private void UpdateAmmo( CwWeaponBase weapon, CwEffectiveStats stats )
    {
        var cfg = weapon.Config;
        int mag = weapon.ShotsInMagazine;
        int reserve = weapon.ReserveAmmo;
        int size = Math.Max( 1, stats.MagSize );

        if ( weapon.LauncherActive )
        {
            mag = weapon.LauncherLoaded ? 1 : 0;
            reserve = weapon.LauncherGrenades - mag;
            size = 1;
        }

        bool thrown = cfg.IsProjectile;
        var name = cfg.DisplayName.ToUpperInvariant();
        var caliber = weapon.LauncherActive ? (weapon.LauncherRound == CwLauncherRound.Explosive ? "40 mm High Explosive" : $"40 mm {weapon.LauncherRound}") : CwRegistry.GetAmmo( cfg.AmmoType )?.DisplayName ?? cfg.AmmoType;
        _title.Text = string.IsNullOrEmpty( caliber ) ? name : $"{name}  ·  {caliber}";
        _reserve.Text = thrown ? "" : $"/ {reserve}";
        if ( !thrown && !weapon.LauncherActive && weapon.HasChamberedRound ) mag++;
        _mag.Text = $"{(thrown ? mag + reserve : mag)}";
        _mag.SetClass( "low", !thrown && mag <= size / 4 );
        _mode.Text = thrown ? "" : weapon.LauncherActive ? "LAUNCHER" : weapon.ActiveFireMode.ToString().ToUpperInvariant();

        _bar.SetClass( "hidden", thrown );
        _barFill.Style.Width = Length.Percent( Math.Min( 100f, mag * 100f / size ) );
    }

    // The tag's dot rides the gun; clamped so the tag stays on screen and off the sights
    private void PlaceTag( CwWeaponBase weapon )
    {
        var screen = Screen.Size * Panel.ScaleFromScreen;
        var centre = screen * 0.5f;
        var dot = centre + new Vector2( 240f, 300f );

        var anchor = weapon.TagAnchor;
        if ( anchor.HasValue ) dot = anchor.Value * screen;

        // A measured centre is followed wherever it goes, a guessed one is kept clear of the crosshair
        bool exact = anchor.HasValue && weapon.Config.BodyCentre.HasValue;
        _tag.Style.Left = Length.Pixels( dot.x.Clamp( exact ? 0f : centre.x + 60f, screen.x - 500f ) );
        _tag.Style.Top = Length.Pixels( dot.y.Clamp( exact ? 0f : centre.y + 100f, screen.y - 40f ) );
    }

    private float PixelsPerTangent( CameraComponent camera ) => Screen.Width * 0.5f * Panel.ScaleFromScreen / CwMath.HalfWidth( camera );

    // The gap matches the cone the bullets can leave in
    private void UpdateCrosshair( CwWeaponBase weapon )
    {
        var camera = Scene.Camera;
        if ( camera == null ) return;

        float gap = MathF.Tan( weapon.CurrentSpreadDegrees.DegreeToRadian() ) * PixelsPerTangent( camera );
        bool shotgun = weapon.Config.Pellets > 1;
        foreach ( var tick in _ticks ) tick.SetClass( "hidden", shotgun );
        foreach ( var piece in _ring ) piece.SetClass( "hidden", !shotgun );
        // Only the ring has a centre dot
        _ringDot.SetClass( "hidden", !shotgun );

        float size = CwPreferences.CrosshairScale();
        var color = CwPreferences.GetCrosshairColor();
        if ( shotgun ) PlaceRing( MathF.Max( 24f, gap ), size, color );
        else PlaceTicks( MathF.Max( 10f, gap ), size, color );
    }

    // Four lines: left, right, top, bottom
    private void PlaceTicks( float gap, float size, Color color )
    {
        for ( int i = 0; i < _ticks.Count; i++ )
        {
            bool flat = i < 2, far = i % 2 == 1;
            float along = far ? gap : -gap - 17f * size;
            _ticks[i].Style.Width = Length.Pixels( (flat ? 17f : 5f) * size );
            _ticks[i].Style.Height = Length.Pixels( (flat ? 5f : 17f) * size );
            _ticks[i].Style.MarginLeft = Length.Pixels( flat ? along : -2.5f * size );
            _ticks[i].Style.MarginTop = Length.Pixels( flat ? -2.5f * size : along );
            _ticks[i].Style.BackgroundColor = color;
        }
    }

    private static float PieceDegrees( int index ) => index / PiecesPerArc * 90f - ArcDegrees * 0.5f + (index % PiecesPerArc + 0.5f) * ArcDegrees / PiecesPerArc;

    // A ring in four arcs, built from short straight pieces
    private void PlaceRing( float radius, float size, Color color )
    {
        _ringDot.Style.Width = _ringDot.Style.Height = Length.Pixels( 4f * size );
        _ringDot.Style.Left = _ringDot.Style.Top = Length.Pixels( -2f * size );
        _ringDot.Style.BackgroundColor = color;
        float length = radius * ArcDegrees.DegreeToRadian() / PiecesPerArc + 1f;
        for ( int i = 0; i < _ring.Count; i++ )
        {
            float radians = PieceDegrees( i ).DegreeToRadian();
            var piece = _ring[i];
            piece.Style.Width = Length.Pixels( length );
            piece.Style.Height = Length.Pixels( 4f * size );
            piece.Style.BackgroundColor = color;
            piece.Style.MarginLeft = Length.Pixels( MathF.Cos( radians ) * radius - length * 0.5f );
            piece.Style.MarginTop = Length.Pixels( MathF.Sin( radians ) * radius - 2f * size );
        }
    }

    private void PlaceRanges()
    {
        var camera = Scene.Camera;
        if ( camera == null ) return;

        float perTangent = PixelsPerTangent( camera );
        float gravity = Scene.PhysicsWorld.Gravity.Length;

        float lowest = 0f;
        for ( int i = 0; i < _marks.Count; i++ )
        {
            float drop = gravity * RangeMetres[i] * CwMath.UnitsPerMetre / (2f * CwWeaponBase.LauncherSpeed * CwWeaponBase.LauncherSpeed);
            lowest = drop * perTangent;
            _marks[i].Style.Top = Length.Pixels( lowest - 1.5f );
        }
        _stem.Style.Height = Length.Pixels( MathF.Max( 0f, lowest - 6f ) );
    }

    private void UpdateAction( CwWeaponBase weapon, CwEffectiveStats stats, bool show )
    {
        int attachments = weapon.EquippedAttachments.Count;

        if ( _watched == weapon )
        {
            if ( _laser != weapon.LaserOn && stats.HasLaser ) Toast( weapon.LaserOn ? "LASER ON" : "LASER OFF" );
            if ( _bipod != weapon.BipodDeployed ) Toast( weapon.BipodDeployed ? "BIPOD DEPLOYED" : "BIPOD FOLDED" );
            if ( _highReady != weapon.IsHighReady && weapon.IsAiming ) Toast( weapon.IsHighReady ? "HIGH READY" : "SIGHTS" );
            if ( _attachments != attachments ) Toast( attachments > _attachments ? "ATTACHMENT FITTED" : "ATTACHMENT REMOVED" );
        }
        else _toastUntil = 0f;

        _watched = weapon;
        _laser = weapon.LaserOn;
        _bipod = weapon.BipodDeployed;
        _highReady = weapon.IsHighReady;
        _attachments = attachments;

        string text = null;
        bool hints = CwPreferences.IsOn( "hudhints" );
        bool gun = !weapon.Config.IsProjectile && !weapon.LauncherActive;
        if ( weapon.IsCwReloading ) text = "RELOADING";
        else if ( Time.Now < _toastUntil ) text = _toastText;
        else if ( gun && !weapon.HasAnyAmmo )
            text = weapon.ReserveAmmo <= 0 ? "NO AMMO" : hints ? $"‹ {CwBinds.ActionLabel( "reload" )} ›   RELOAD" : null;
        else if ( hints && weapon.CanDeployBipod && CwBinds.IsSet( CwBinds.Bipod ) ) text = $"‹ {CwBinds.Label( CwBinds.Bipod )} ›   DEPLOY BIPOD";
        else if ( weapon.IsAiming && weapon.FindEquipped( x => x.MinMagnification > 0f ) != null ) text = $"ZOOM {weapon.ScopeZoom:0.0}x";
        else if ( hints && weapon.CanHighReady && !weapon.IsHighReady && CwBinds.IsSet( CwBinds.HighReady ) ) text = $"‹ {CwBinds.Label( CwBinds.HighReady )} ›   HIGH READY";

        _action.SetClass( "show", show && text != null );
        if ( text == null ) return;
        _actionText.Text = text;
    }

    private void Toast( string text )
    {
        _toastText = text;
        _toastUntil = Time.Now + ToastSeconds;
    }
}
