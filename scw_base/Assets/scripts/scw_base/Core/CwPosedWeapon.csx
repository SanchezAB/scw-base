/// <summary>Left-hand pose used while a foregrip is mounted, as bone positions relative to the weapon's BodyBone.</summary>
public sealed class CwGripPose
{
    /// <summary>How far through each animation (0-1) the hand returns to the grip.</summary>
    public float ReloadCycle { get; set; }
    public float ReloadEmptyCycle { get; set; }
    public float DrawCycle { get; set; }
    public List<CwAttachmentMount> Bones { get; set; } = new();
}

/// <summary>
/// The class to build a gun on. Adds posing to <see cref="CwWeaponBase"/>: true gun proportions, a separate aim pose per
/// optic, and the left hand holding a mounted foregrip.
/// </summary>
public class CwPosedWeapon : CwWeaponBase
{
    /// <summary>
    /// Aim poses by name; they replace the config's AimPos and AimAng. "irons" is the gun without an optic and has to be there.
    /// An optic's id is the pose behind that optic. "irons+id" is the iron sights while that part, such as a barrel, is on the gun.
    /// </summary>
    protected virtual Dictionary<string, CwAttachmentMount> AimPoses => null;
    protected virtual CwGripPose GripPose => null;
    /// <summary>Where BodyBone sits in a world model that lacks that bone, and how much bigger that model is.</summary>
    protected virtual CwAttachmentMount WorldBodyFrame => null;

    // Weapons without a foregrip pose: the hand returns once the animation is nearly over
    static readonly CwGripPose DefaultGrip = new() { ReloadCycle = 0.85f, ReloadEmptyCycle = 0.85f, DrawCycle = 0.85f };

    const string InvisibleMaterial = "scw/materials/invisible.vmat";
    /// <summary>Share of the screen between the menu's two panels.</summary>
    const float MenuWidth = 0.45f;
    const float MenuZoom = 0.5f;
    Vector3 _menuAnchor, _menuLocal;
    Vector2 _menuTurn, _menuPan;
    float _menuWheel;
    CwAttachmentSlot? _menuFocus;
    bool _menuPosed;

    bool _handsHidden;
    bool _boltMoved;
    float _gripBlend;
    float _launcherBlend;
    bool _handFree;
    bool _launcherArm;
    readonly CwOpticView _optic = new();

    protected override void OnUpdate()
    {
        base.OnUpdate();

        MoveForParts( ViewModel, "cw_att_" );
        MoveForParts( WorldModel, "cw_wm_att_" );

        if ( WorldBodyFrame == null || !WorldModel.IsValid() ) return;
        foreach ( var go in WorldModel.GetAllObjects( true ) )
        {
            if ( go.Name != "cw_wm_gun_frame" ) continue;
            go.LocalPosition = WorldBodyFrame.LocalPos;
            go.LocalRotation = WorldBodyFrame.LocalAng.ToRotation();
            go.LocalScale = WorldBodyFrame.Scale;
        }
    }

    // CW 2.0 AttachmentPosDependency: a mount named "attachment+part" is used while that part is on the gun.
    // A barrel or handguard (Receiver slot) wins over an optic. Without such a part it stays where CwGunParts put it.
    void MoveForParts( GameObject root, string prefix )
    {
        var mounts = Config?.AttachmentMounts;
        if ( mounts == null || !root.IsValid() ) return;

        foreach ( var go in root.GetAllObjects( true ) )
        {
            if ( !go.Name.StartsWith( prefix ) ) continue;
            var id = go.Name.Substring( prefix.Length );
            foreach ( var part in EquippedAttachments )
            {
                if ( !mounts.TryGetValue( id + "+" + part, out var moved ) ) continue;
                go.LocalPosition = moved.LocalPos;
                if ( CwRegistry.GetAttachment( part )?.Slot == CwAttachmentSlot.Receiver ) break;
            }
        }
    }

    protected override void OnPreRender()
    {
        if ( !IsMine || !IsActive )
        {
            base.OnPreRender();
            return;
        }

        SelectAimPose();
        base.OnPreRender();
        UpdateBolt();
        UpdateGripHand();
        UpdateLauncherHand();
        UpdateOptic();
    }

    protected override void UpdateViewModelPose()
    {
        base.UpdateViewModelPose();
        RemoveDepthSquash();
        var smr = GetVmRenderer();
        if ( ViewModel.IsValid() && smr.IsValid() && !Shared.MenuIsOpen && !IsBusy && !IsHighReady && !LauncherActive )
            ViewModel.WorldPosition += _optic.KeepFromEye( VmOpticConfig, VmOptic, smr, AimBlend );
    }

    protected override void OnHolstered()
    {
        base.OnHolstered();
        _optic.Clear();
        _handsHidden = false;
    }

    protected override void OnDestroy()
    {
        _optic.Clear();
        base.OnDestroy();
    }

    protected override float IronsForward => IsPistol ? 0f : Irons()?.LocalPos.x ?? base.IronsForward;

    CwAttachmentMount Irons()
    {
        if ( AimPoses == null ) return null;
        if ( AimPoses.TryGetValue( "irons", out var pose ) ) return pose;
        CwRegistry.Warn( $"the AimPoses of weapon \"{Config?.Id}\" have no \"irons\" entry, so its iron sights do not line up." );
        return null;
    }

    protected override Rotation GunAim()
        => VmGunFrame.IsValid() ? _optic.GunAim( VmGunFrame, Config, base.GunAim() ) : base.GunAim();

    // Every override is set again each frame, so clearing them all here is safe
    void UpdateBolt()
    {
        var smr = GetVmRenderer();
        if ( !smr.IsValid() || !smr.Active ) return;

        if ( _boltMoved ) smr.SceneModel?.ClearBoneOverrides();
        _boltMoved = BoltIsMoving && !Shared.MenuIsOpen;
        if ( !Shared.MenuIsOpen ) ApplyBoltOffset( smr );
    }

    void UpdateOptic()
    {
        var smr = GetVmRenderer();
        if ( !smr.IsValid() || !VmGunFrame.IsValid() || Owner?.Controller is not { ThirdPerson: false } )
        {
            _optic.Clear();
            return;
        }

        FitMenuPose( smr );
        bool lowered = Shared.MenuIsOpen || IsBusy || IsHighReady || LauncherActive;
        _optic.Zoom = ScopeZoom;
        _optic.Update( VmOpticConfig, VmOptic, VmGunFrame, smr, Config, lowered ? 0f : AimBlend, Scene.Camera );

        // A "_tint" reticle has a white dot that takes the player's reticle colour
        if ( VmOptic.IsValid() && VmOpticConfig.ReticleTexture.EndsWith( "_tint.png" ) )
            VmOptic.Components.Get<ModelRenderer>()?.Attributes.Set( "ReticleTint", CwPreferences.GetReticleColor( VmOpticConfig.Id ) );
    }

    void SelectAimPose()
    {
        if ( AimPoses == null ) return;

        var pose = Irons();
        // A barrel variant moves the iron sights; a mounted optic still wins
        foreach ( var id in EquippedAttachments )
            if ( AimPoses.TryGetValue( "irons+" + id, out var irons ) ) pose = irons;
        foreach ( var id in EquippedAttachments )
            if ( AimPoses.TryGetValue( id, out var p ) ) pose = p;

        if ( LauncherActive && Config.LauncherHold != null ) pose = Config.LauncherHold.Aim;
        if ( pose == null ) return;

        // Only the local player's active weapon reads its config's aim pose, so writing the shared config is safe.
        // CW 2.0 holds pistols out at arm's length to aim. Here they stay as close as at the hip.
        Config.AimPos = IsPistol ? pose.LocalPos.WithX( 0f ) : pose.LocalPos;
        Config.AimAng = pose.LocalAng;
    }

    // Sandbox scales the viewmodel's X to fake its own FOV. CW 2.0 guns point along Y, so that thins them instead.
    void RemoveDepthSquash()
    {
        var vm = ViewModel;
        var cam = Scene.Camera;
        if ( !vm.IsValid() || cam == null ) return;

        float depth = vm.WorldScale.x;
        if ( depth < 0.01f ) return;

        var local = cam.WorldTransform.ToLocal( vm.WorldTransform );
        vm.WorldPosition = cam.WorldTransform.PointToWorld( local.Position.WithX( local.Position.x / depth ) );
        vm.WorldScale = Vector3.One;
    }

    void ResetMenuView()
    {
        Shared.MenuPan = default;
        Shared.MenuTurn = default;
        Shared.MenuWheel = 0f;
    }

    // Turns the gun side-on and backs it off until all of it fits between the menu's panels.
    void FitMenuPose( SkinnedModelRenderer smr )
    {
        bool open = Shared.MenuIsOpen && Shared.MenuTargetWeapon == this;
        if ( open != _handsHidden )
        {
            _handsHidden = open;
            // At that distance the arms would end in mid-air.
            if ( open ) smr.SetMaterialOverride( Material.Load( InvisibleMaterial ), "arms" );
            else
            {
                smr.ClearMaterialOverrides();
                smr.SceneModel?.ClearBoneOverrides();
            }
        }
        if ( !open )
        {
            _menuPosed = false;
            if ( Shared.MenuTargetWeapon == null ) ResetMenuView();
            return;
        }

        foreach ( var name in Config.SpareMagazineBones )
        {
            var spare = smr.Model.Bones.GetBone( name );
            if ( spare != null ) smr.SceneModel?.SetBoneOverride( spare.Index, new Transform( Vector3.Zero, Rotation.Identity, 0f ) );
        }

        var world = Model.Load( Config.WorldModelPath );
        if ( world == null ) return;
        var size = world.Bounds.Size;
        float length = MathF.Max( size.x, MathF.Max( size.y, size.z ) ) / (WorldBodyFrame != null ? WorldBodyFrame.Scale : 1f);
        // Some world models still carry the invisible arms, which makes a pistol measure as long as a rifle.
        if ( world.Materials.Any( m => m != null && m.Name.EndsWith( "/invisible.vmat" ) ) ) length = MathF.Min( length, Config.BarrelMountPos.x * 2.2f );

        var body = Config.BodyCentre.HasValue ? smr.GetBoneObject( Config.BodyBone ) : null;
        // Something small must not be brought right up to the eye to fill the space
        if ( body != null ) length = MathF.Max( length, 18f );

        var cam = Scene.Camera;
        float halfWidth = CwMath.HalfWidth( cam );

        // Another slot starts from its own view again
        if ( !_menuPosed || Shared.MenuFocus != _menuFocus )
        {
            ResetMenuView();
            _menuFocus = Shared.MenuFocus;
        }

        // A gun is framed in the space the panels leave (in the menu's units, 1080 high); small items stay in the middle
        float wide = 1080f * Screen.Width / Screen.Height;
        float left = Shared.MenuFocus.HasValue ? 650f : 358f;
        float right = wide - 430f;
        float fill = body != null ? MenuWidth : (right - left) / wide;
        float shift = body != null ? 0f : (left + right) * 0.5f / wide - 0.5f;
        var part = body == null && Shared.MenuFocus.HasValue ? CwGunParts.PartPoint( smr, VmGunFrame, Config, Shared.MenuFocus.Value, length ) : null;

        var ang = new Angles( 4f, 65f, -6f );
        // A pistol filling the whole space would be in the player's face
        float span = MathF.Max( length, 16f );
        float distance = span * (0.5f * MathF.Sin( 65f.DegreeToRadian() ) / (halfWidth * fill) + 0.21f);
        float lean = 0f;
        if ( body == null )
        {
            // Turned 65 degrees, the stock is much nearer than the muzzle and draws bigger: solve for both ends
            float both = 2f * halfWidth * fill;
            float k = (0.906f + MathF.Sqrt( 0.821f + 0.09f * both * both * 2f )) / (2f * both);
            distance = span * k;
            if ( !part.HasValue ) lean = 0.095f / (k * k - 0.045f) * distance * (length / span);
        }
        if ( part.HasValue ) distance *= MenuZoom;
        var middle = body != null ? body.WorldTransform.PointToWorld( Config.BodyCentre.Value )
            : VmGunFrame.WorldTransform.PointToWorld( Config.BarrelMountPos + new Vector3( length * -0.5f, 0f, -1f ) );
        if ( part.HasValue ) middle = part.Value;
        var local = smr.WorldTransform.PointToLocal( middle );
        // Only the local player's active weapon reads its config's menu pose, like AimPos in SelectAimPose.
        var anchor = new Vector3( distance, shift * -2f * halfWidth * distance + lean, 0f );
        float ease = _menuPosed ? MathF.Min( 1f, Time.Delta * 8f ) : 1f;
        _menuAnchor = Vector3.Lerp( _menuAnchor, anchor, ease );
        _menuLocal = Vector3.Lerp( _menuLocal, local, ease );
        _menuTurn = Vector2.Lerp( _menuTurn, Shared.MenuTurn, _menuPosed ? MathF.Min( 1f, Time.Delta * 20f ) : 1f );
        _menuWheel = MathX.Lerp( _menuWheel, Shared.MenuWheel, ease );
        // Never slid off the screen; zoomed in there is more gun, so it may go further
        float reach = 0.4f * MathF.Max( 1f, MathF.Pow( 0.9f, -_menuWheel ) );
        Shared.MenuPan = new Vector2( Math.Clamp( Shared.MenuPan.x, -reach, reach ), Math.Clamp( Shared.MenuPan.y, -reach, reach ) );
        _menuPan = Vector2.Lerp( _menuPan, Shared.MenuPan, _menuPosed ? MathF.Min( 1f, Time.Delta * 20f ) : 1f );
        _menuPosed = true;

        // Turned about the point in the middle of the view, so that point stays where it is
        var rot = new Angles( 0f, _menuTurn.x, 0f ).ToRotation() * new Angles( _menuTurn.y, 0f, 0f ).ToRotation() * ang.ToRotation();
        var seen = _menuAnchor.WithX( _menuAnchor.x * MathF.Pow( 0.9f, _menuWheel ) );
        // Zooming keeps that point on the same spot of the screen
        float closer = seen.x / _menuAnchor.x;
        seen = new Vector3( seen.x, seen.y * closer, seen.z * closer );
        float across = 2f * halfWidth * seen.x;
        seen += new Vector3( 0f, -_menuPan.x * across, -_menuPan.y * across * Screen.Height / Screen.Width );
        Config.CustomizePos = seen - rot * new Angles( 0f, -90f, 0f ).ToRotation() * _menuLocal;
        Config.CustomizeAng = rot.Angles();
    }

    void UpdateGripHand()
    {
        var smr = GetVmRenderer();
        if ( !smr.IsValid() || !smr.Active ) return;

        _handFree = HandIsFree( smr );
        var grip = GripPose;
        if ( grip == null ) return;
        bool hold = _handFree && FindEquipped( x => x.IsForegrip ) != null;
        _gripBlend = _gripBlend.LerpTo( hold ? 1f : 0f, MathF.Min( 1f, Time.Delta * 15f ) );
        if ( !hold && _gripBlend < 0.01f )
        {
            if ( _gripBlend > 0f ) smr.SceneModel.ClearBoneOverrides();
            _gripBlend = 0f;
            return;
        }

        if ( !smr.TryGetBoneTransformAnimation( Config.BodyBone, out var body ) ) return;
        foreach ( var bone in grip.Bones )
        {
            if ( !smr.TryGetBoneTransformAnimation( bone.BoneName, out var anim ) ) continue;
            var target = body.ToWorld( new Transform( bone.LocalPos, bone.LocalAng.ToRotation() ) );
            // Animated bones are in the scene model's last transform; SetBoneTransform misplaces them on viewmodels.
            var local = smr.SceneModel.Transform.ToLocal( anim.LerpTo( target, _gripBlend ) );
            smr.SceneModel.SetBoneOverride( smr.Model.Bones.GetBone( bone.BoneName ).Index, local );
        }
    }

    // CW 2.0: the hand moves out to the launcher's tube, and in launcher mode the launcher's own animated arm takes its place
    void UpdateLauncherHand()
    {
        var hold = Config.LauncherHold;
        var smr = GetVmRenderer();
        if ( hold == null || !smr.IsValid() || !smr.Active ) return;

        bool arm = LauncherActive && VmLauncher.IsValid() && !Shared.MenuIsOpen;
        if ( VmLauncher.IsValid() ) VmLauncher.SetBodyGroup( "hands", arm ? 1 : 0 );
        bool free = VmLauncher.IsValid() && _handFree;
        _launcherBlend = _launcherBlend.LerpTo( free ? 1f : 0f, MathF.Min( 1f, Time.Delta * 15f ) );
        if ( !arm && _launcherBlend < 0.01f )
        {
            if ( _launcherBlend > 0f || _launcherArm ) smr.SceneModel?.ClearBoneOverrides();
            _launcherBlend = 0f;
            _launcherArm = false;
            return;
        }
        _launcherArm = arm;

        foreach ( var name in hold.ArmBones )
        {
            var root = smr.Model.Bones.GetBone( name );
            if ( root != null ) MoveArm( smr, root, smr.WorldRotation * hold.ArmOffset * _launcherBlend, arm );
        }
    }

    static void MoveArm( SkinnedModelRenderer smr, BoneCollection.Bone bone, Vector3 offset, bool hide )
    {
        if ( hide ) smr.SceneModel.SetBoneOverride( bone.Index, new Transform( Vector3.Zero, Rotation.Identity, 0f ) );
        else if ( smr.TryGetBoneTransformAnimation( bone, out var anim ) )
            smr.SceneModel.SetBoneOverride( bone.Index, smr.SceneModel.Transform.ToLocal( anim.WithPosition( anim.Position + offset ) ) );
        foreach ( var child in bone.Children ) MoveArm( smr, child, offset, hide );
    }

    bool HandIsFree( SkinnedModelRenderer smr )
    {
        var grip = GripPose ?? DefaultGrip;
        if ( Config.ShellReload && IsCwReloading ) return false;

        var seq = smr.Sequence;
        if ( seq.Duration <= 0f ) return true;

        float cycle = seq.Time / seq.Duration;
        if ( IsCwReloading && seq.Name == Config.AnimReloadEmpty && ShotsInMagazine == 0 ) return cycle >= grip.ReloadEmptyCycle;
        if ( seq.Name == Config.AnimReload || seq.Name == Config.AnimReloadEmpty ) return cycle >= grip.ReloadCycle;
        if ( seq.Name == Config.AnimDraw ) return cycle >= grip.DrawCycle;
        return true;
    }
}
