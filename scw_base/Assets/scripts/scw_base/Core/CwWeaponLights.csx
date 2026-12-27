/// <summary>A gun's laser beam, drawn by each machine for itself.</summary>
public sealed class CwWeaponLights
{
    private const float LaserRange = 8000f;
    private const string DotTexture = "scw/materials/laser_dot.png";

    SceneLineObject _line;
    GameObject _dotGo;
    SpriteRenderer _dot;
    SpriteRenderer _glow;

    /// <summary>A glowing dot on whatever the laser hits, and a faint trace of beam at the module.</summary>
    /// <param name="zoom">What a scope the player looks through would magnify it by.</param>
    public void UpdateLaser( PlayerController holder, ModelRenderer module, Rotation aim, Color color, float zoom )
    {
        var scene = holder.Scene;
        var bounds = module.Model.Bounds;
        var start = module.WorldTransform.PointToWorld( bounds.Center );
        start += aim.Forward * (bounds.Size.x * 0.5f * module.WorldScale.x);
        var tr = scene.Trace.Ray( start, start + aim.Forward * LaserRange )
            .IgnoreGameObjectHierarchy( holder.GameObject )
            .WithoutTags( "playercontroller", "trigger", "playerclip" )
            .UseHitboxes()
            .Run();

        if ( !_line.IsValid() )
        {
            _line = NewLine( scene );
            _dotGo = new GameObject( true, "cw_laser_dot" );
            _dotGo.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
            _dot = NewSprite( _dotGo );
            _glow = NewSprite( _dotGo );
        }

        var end = tr.Hit ? tr.HitPosition : tr.EndPosition;
        var eye = scene.Camera != null ? scene.Camera.WorldPosition : start;
        DrawTrace( start, end, MathF.Max( 4f, eye.Distance( start ) ) / zoom, color );

        _dotGo.Enabled = tr.Hit;
        if ( !tr.Hit ) return;
        float seen = eye.Distance( end );
        float faded = Math.Clamp( 1f - tr.Distance / LaserRange, 0f, 1f );
        float size = (0.5f + seen * 0.0063f) / MathF.Sqrt( zoom );
        // Towards the eye, or an uneven wall cuts the glow in half
        _dotGo.WorldPosition = end + tr.Normal * 0.5f + (eye - end).Normal * MathF.Min( size * 2f, seen * 0.5f );
        // Brighter than white, so the middle fills in and the soft edge turns sharp
        _dot.Color = (Color.Lerp( color, Color.White, 0.7f ) * 8f).WithAlpha( 0.4f + 0.6f * faded );
        _dot.Size = new Vector2( size, size );
        // It adds to the wall behind it, so it shows most in the dark
        _glow.Color = color.WithAlpha( 0.4f );
        _glow.Size = new Vector2( size, size ) * 3f;
    }

    // Not a LineRenderer: it may draw before the weapon's OnPreRender, and the beam then trails the gun by a frame
    static SceneLineObject NewLine( Scene scene )
    {
        var line = new SceneLineObject( scene.SceneWorld );
        // A copy, because the soft edge has to be the material's own texture
        line.Material = Material.Load( "materials/default/default_line.vmat" ).CreateCopy();
        line.Material.Set( "g_tColor", Texture.Load( DotTexture ) );
        line.Lighting = false;
        line.Flags.CastShadows = false;
        // Opaque lines ignore alpha: the beam was a solid bar with a hard end
        line.Flags.IsOpaque = false;
        line.Flags.IsTranslucent = true;
        line.Attributes.SetCombo( "D_OPAQUE", 0 );
        // Adds to what is behind it, as light does
        line.Attributes.SetCombo( "D_BLEND", 1 );
        return line;
    }

    static SpriteRenderer NewSprite( GameObject go )
    {
        var sprite = go.Components.Create<SpriteRenderer>();
        sprite.Sprite = Sprite.FromTexture( Texture.Load( DotTexture ) );
        sprite.Lighting = false;
        sprite.Shadows = false;
        sprite.Additive = true;
        return sprite;
    }

    // Clean air hardly shows a laser: gone within two metres
    void DrawTrace( Vector3 from, Vector3 to, float eyeDistance, Color color )
    {
        var step = (to - from).Normal * MathF.Min( from.Distance( to ), 72f ) / 12f;
        float length = step.Length;
        _line.StartLine();
        for ( int i = 0; i <= 12; i++ )
        {
            // 0.5 along it all: only the texture's cross-section is used
            _line.AddLinePoint( from + step * i, color.WithAlpha( 0.4f * MathF.Exp( -length * i / 14f ) ), eyeDistance * 0.0028f, 0.5f );
        }
        _line.EndLine();
    }

    public void ClearLaser()
    {
        _line?.Delete();
        _line = null;
        if ( _dotGo.IsValid() ) _dotGo.Destroy();
        _dotGo = null;
        _dot = null;
        _glow = null;
    }

    public void Clear()
    {
        ClearLaser();
    }
}
