using Sandbox.Rendering;

/// <summary>
/// Other players' and NPCs' bullets passing this player: a crack or a whizz, and edges of the screen that blur and darken under fire.
/// Every machine flies all bullets already, so nothing extra is sent.
/// </summary>
public sealed class CwNearMiss : BasePostProcess
{
    private const string CrackSound = "scw/sounds/bullet_crack.sound";
    private const string WhizzSound = "scw/sounds/bullet_whizz.sound";
    public const float SpeedOfSound = 343f * CwMath.UnitsPerMetre;
    private const float CrackReach = 6f * CwMath.UnitsPerMetre;
    private const float WhizzReach = 2.5f * CwMath.UnitsPerMetre;
    private const float SuppressReach = 3f * CwMath.UnitsPerMetre;
    /// <summary>Shorter flights are a friend shooting right beside you.</summary>
    private const float ShortestFlight = 5f * CwMath.UnitsPerMetre;
    private const float PerMiss = 0.2f;
    private const float FadeSeconds = 1.5f;

    private Material _material;
    private float _nextAt;
    private float _suppression;
    private float _suppressedAt;

    /// <summary>Called after a bullet's step, with where it was, how fast and how far it had flown before that.</summary>
    // shortcut: takes the step as one straight line, so in the frame a bullet bounces it can be heard just behind the wall
    public static void Check( Scene scene, CwBullet b, Vector3 from, Vector3 velocity, float flown )
    {
        // Not your own, and each bullet once
        if ( b.Heard || !b.Weapon.IsValid() || b.Weapon.IsMine ) return;
        // A dedicated server has no camera
        var camera = scene.Camera;
        if ( !camera.IsValid() ) return;

        var ear = camera.WorldPosition;
        var to = from + velocity.Normal * (b.Distance - flown);
        float along = Along( from, to, ear );
        // Not past yet, or stopped by a wall or this player before it could pass
        if ( !(along > 0f && along <= 1f) ) return;

        var closest = from + (to - from) * along;
        float distance = ear.Distance( closest );
        bool supersonic = velocity.Length > SpeedOfSound;
        if ( distance > (supersonic ? CrackReach : WhizzReach) || flown + from.Distance( closest ) < ShortestFlight ) return;
        b.Heard = true;

        // shortcut: one near miss per 0.04 s, so pellets and crossfire stay cheap, but the closest of a bunch may be skipped
        var miss = camera.GameObject.Components.GetOrCreate<CwNearMiss>();
        if ( Time.Now < miss._nextAt ) return;
        miss._nextAt = Time.Now + 0.04f;

        Sound.Play( supersonic ? CrackSound : WhizzSound, closest );
        if ( distance > SuppressReach || CwServerRules.Get( CwServerRules.Suppression ) <= 0f ) return;
        // A bullet on the other side of a wall is no threat
        if ( scene.Trace.Ray( ear, closest ).WithoutTags( "player", "playercontroller", "trigger", "playerclip", "textscreen_grab" ).Run().Hit ) return;

        miss._suppression = Built( Faded( miss._suppression, Time.Now - miss._suppressedAt ), distance / SuppressReach );
        miss._suppressedAt = Time.Now;
    }

    /// <summary>Where on the line the point is closest: 0 at the start, 1 at the end, outside that before or after it.</summary>
    public static float Along( Vector3 from, Vector3 to, Vector3 point )
        => Vector3.Dot( point - from, to - from ) / (to - from).LengthSquared;

    /// <summary>One more near miss: closest is 0 beside the ear and 1 at the end of the reach.</summary>
    public static float Built( float suppression, float closest ) => MathF.Min( 1f, suppression + PerMiss * (1f - 0.5f * closest) );

    public static float Faded( float suppression, float seconds ) => MathF.Max( 0f, suppression - seconds / FadeSeconds );

    public override void Render()
    {
        float strength = Faded( _suppression, Time.Now - _suppressedAt ) * CwServerRules.Get( CwServerRules.Suppression );
        if ( strength < 0.01f ) return;

        _material ??= Material.FromShader( "scw/shaders/cw_aim_blur.shader" );
        // The shader keeps the middle of the screen sharp and bright
        Attributes.Set( "Strength", strength * 0.6f );
        // Above 1 the black reaches in from the corners
        Attributes.Set( "Dark", strength * 1.1f );
        // By hand, because scripts cannot use BlitMode
        var list = new CommandList( "CwNearMiss" );
        list.GrabFrameTexture( "ColorBuffer", true );
        list.Blit( _material, Attributes );
        InsertCommandList( list, Stage.AfterPostProcess, 201, "CwNearMiss" );
    }
}
