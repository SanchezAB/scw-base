/// <summary>
/// First-person optics. A red dot is a sprite at the lens that points where the gun points, so it moves with the
/// sight. A magnified scope shows a second camera on the model's own eyepiece (its lens/rt material).
/// </summary>
public sealed class CwOpticView
{
    GameObject _dotGo;
    SpriteRenderer _dot;
    string _dotTexture;
    GameObject _camGo;
    CameraComponent _cam;
    Texture _picture;
    GameObject _preparedFor;
    ModelRenderer _lens;
    bool _hasIdle;
    Rotation _idleGun;
    GameObject _idleLensOf;
    Vector3 _idleLens;

    /// <summary>What a magnified scope magnifies right now. Not a parameter of Update: scripts cannot call with more than seven.</summary>
    public float Zoom { get; set; } = 1f;

    /// <param name="optic">What LensPos is relative to: the attachment's mesh, or the gun frame for a built-in scope.</param>
    public void Update( CwAttachmentConfig att, GameObject optic, GameObject gun, SkinnedModelRenderer smr, CwWeaponConfig cfg, float aim, CameraComponent view )
    {
        // Averaged over the idle clip, so breathing moves the sight but not its zero.
        if ( smr.Sequence.Name == cfg.AnimIdle )
        {
            var now = smr.WorldRotation.Inverse * gun.WorldRotation;
            _idleGun = _hasIdle ? Rotation.Slerp( _idleGun, now, MathF.Min( 1f, Time.Delta ) ) : now;
            _hasIdle = true;
            if ( att != null && optic.IsValid() )
            {
                _idleLensOf = optic;
                _idleLens = smr.WorldTransform.PointToLocal( optic.WorldTransform.PointToWorld( att.LensPos ) );
            }
        }

        if ( att == null || !optic.IsValid() )
        {
            HideDot();
            CloseScope();
            return;
        }

        var eye = view.WorldPosition;
        var sight = GunAim( gun, cfg, view.WorldRotation );
        var lens = optic.WorldTransform.PointToWorld( att.LensPos );
        float halfWidth = att.LensSize.x * 0.5f * optic.WorldScale.x;
        float halfHeight = att.LensSize.y * 0.5f * optic.WorldScale.x;

        if ( att.Magnification > 1f )
        {
            HideDot();
            UpdateScope( att, optic, smr, aim, view, lens, sight, halfHeight );
            return;
        }

        CloseScope();

        float depth = Vector3.Dot( lens - eye, sight.Forward );
        if ( depth < 0.1f )
        {
            HideDot();
            return;
        }

        var point = eye + sight.Forward * depth;
        var off = sight.Inverse * (point - lens);
        float edge = MathF.Max( MathF.Abs( off.y ) / halfWidth, MathF.Abs( off.z ) / halfHeight );
        if ( edge >= 1f )
        {
            HideDot();
            return;
        }

        if ( !_dotGo.IsValid() )
        {
            _dotGo = NewObject( "cw_reticle" );
            _dotTexture = null;
            _dot = _dotGo.Components.Create<SpriteRenderer>();
            _dot.Lighting = false;
            _dot.Shadows = false;
            _dot.RenderOptions.Game = false;
            _dot.RenderOptions.Overlay = true;
        }
        _dotGo.Enabled = true;
        _dotGo.WorldPosition = point;
        if ( _dotTexture != att.ReticleTexture )
        {
            _dotTexture = att.ReticleTexture;
            _dot.Sprite = Sprite.FromTexture( Texture.Load( _dotTexture ) );
        }
        // CW 2.0 sizes its reticles at 100 units from the eye.
        _dot.Size = new Vector2( 1f, 1f ) * (att.ReticleSize * depth / 100f);
        _dot.Color = CwPreferences.GetReticleColor( att.Id ).WithAlpha( Math.Clamp( (1f - edge) * 6f, 0f, 1f ) );
    }

    /// <summary>How far to move the gun so that its firing animation does not throw a magnified scope into the eye.</summary>
    public Vector3 KeepFromEye( CwAttachmentConfig att, GameObject optic, SkinnedModelRenderer smr, float aim )
    {
        if ( att == null || att.Magnification <= 1f || !optic.IsValid() || optic != _idleLensOf ) return Vector3.Zero;
        var moved = smr.WorldTransform.PointToWorld( _idleLens ) - optic.WorldTransform.PointToWorld( att.LensPos );
        // A little of the kick stays
        return moved * 0.85f * Math.Clamp( (aim - 0.5f) * 2f, 0f, 1f );
    }

    /// <summary>Which way the barrel points: straight ahead when the gun is in its aimed pose.</summary>
    public Rotation GunAim( GameObject gun, CwWeaponConfig cfg, Rotation fallback )
    {
        if ( !_hasIdle ) return fallback;
        return gun.WorldRotation * (cfg.AimAng.ToRotation() * new Angles( 0f, -90f, 0f ).ToRotation() * _idleGun).Inverse;
    }

    void UpdateScope( CwAttachmentConfig att, GameObject optic, SkinnedModelRenderer smr, float aim, CameraComponent view, Vector3 lens, Rotation sight, float radius )
    {
        if ( _preparedFor != optic || !_lens.IsValid() )
        {
            _preparedFor = optic;
            _lens = optic.Components.Get<ModelRenderer>( FindMode.EverythingInSelf ) ?? smr;
        }

        float open = Math.Clamp( (aim - 0.5f) * 2f, 0f, 1f );
        _lens.Attributes.Set( "LensOpen", open );
        Picture( open > 0f );
        if ( open <= 0f )
        {
            if ( _camGo.IsValid() ) _camGo.Enabled = false;
            return;
        }

        if ( !_camGo.IsValid() )
        {
            _camGo = NewObject( "cw_scope_camera" );
            _cam = _camGo.Components.Create<CameraComponent>();
            _cam.IsMainCamera = false;
            _cam.FovAxis = CameraComponent.Axis.Vertical;
            _cam.ZNear = 4f;
            _cam.ZFar = view.ZFar;
            _cam.ClearFlags = ClearFlags.All;
            foreach ( var tag in view.RenderExcludeTags ) _cam.RenderExcludeTags.Add( tag );
            _cam.RenderExcludeTags.Add( "viewmodel" );
            _cam.RenderExcludeTags.Add( "viewer" );
            _picture = Texture.CreateRenderTarget( "cw_scope", ImageFormat.RGBA16161616F, new Vector2( 1f, 1f ) * CwPreferences.GetScopeResolution() );
            _cam.RenderTarget = _picture;
        }
        _camGo.Enabled = true;
        _camGo.WorldPosition = view.WorldPosition;
        _camGo.WorldRotation = view.WorldRotation;

        // The lens spans this much of the eye's view; showing 1/Zoom of that in it is what makes it a true 4x.
        float depth = MathF.Max( 0.5f, Vector3.Dot( lens - view.WorldPosition, view.WorldRotation.Forward ) );
        float fov = 2f * MathF.Atan( radius / depth / Zoom ).RadianToDegree();
        // Some frames are rendered no narrower than 1 degree, so the zoom jumped: never ask for less, the lens crops instead
        _cam.FieldOfView = MathF.Max( 1f, fov );
        _lens.Attributes.Set( "ViewCrop", MathF.Tan( fov.DegreeToRadian() * 0.5f ) / MathF.Tan( _cam.FieldOfView.DegreeToRadian() * 0.5f ) );

        var off = sight.Inverse * (view.WorldPosition + sight.Forward * depth - lens);
        _lens.Attributes.Set( "ScopeView", _picture );
        _lens.Attributes.Set( "ScopeReticle", Texture.Load( att.ReticleTexture ) );
        _lens.Attributes.Set( "LensUv", att.LensUv );
        _lens.Attributes.Set( "EyeOffset", new Vector2( off.y, off.z ) / radius );
    }

    void HideDot()
    {
        if ( _dotGo.IsValid() ) _dotGo.Enabled = false;
    }

    void CloseScope()
    {
        if ( _camGo.IsValid() ) _camGo.Enabled = false;
        if ( _lens.IsValid() ) _lens.Attributes.Set( "LensOpen", 0f );
        Picture( false );
    }

    // Both materials draw the same dark glass until the shader's LensOpen brings in the picture
    void Picture( bool on )
    {
        if ( !_lens.IsValid() ) return;
        // rt.vmat carries the "cw_lens" attribute; the sandbox blocks picking the slot by index
        _lens.SetMaterialOverride( Material.Load( on ? "scw/materials/lens/scope.vmat" : "scw/materials/lens/rt.vmat" ), "cw_lens" );
    }

    public void Clear()
    {
        Picture( false );
        if ( _dotGo.IsValid() ) _dotGo.Destroy();
        if ( _camGo.IsValid() ) _camGo.Destroy();
        if ( _picture != null ) _picture.Dispose();
        _dotGo = null;
        _camGo = null;
        _picture = null;
        _lens = null;
        _preparedFor = null;
        _hasIdle = false;
    }

    static GameObject NewObject( string name )
    {
        var go = new GameObject( true, name );
        go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
        return go;
    }
}
