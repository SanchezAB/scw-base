/// <summary>Finds what a player can steady a gun on: something below it, something beside it, or a place for a bipod.</summary>
public static class CwCover
{
    /// <summary>How far below the eyes cover can be and still carry the gun.</summary>
    private const float RestDepth = 28f;
    /// <summary>Lower than this above the feet is ground, which a crouched player's gun would reach.</summary>
    private const float CoverHeight = 12f;
    /// <summary>How far a surface can be below the bipod's feet, and how far the gun is lifted onto a higher one.</summary>
    private const float BipodSlack = 3f;
    private const float BipodLift = 6f;

    public static bool CanRest( PlayerController player ) => CanRestOn( player ) || CanBraceOn( player );

    /// <summary>Something solid, and not a player.</summary>
    public static bool IsCover( SceneTraceResult tr )
        => tr.Hit && tr.GameObject?.Components.Get<PlayerController>( FindMode.EverythingInSelfAndAncestors ) == null;

    // Free space ahead of the eye and a surface up to chest depth below it. CW 2.0 only reaches 15 units down, which misses most sandbags and barriers.
    static bool CanRestOn( PlayerController player )
    {
        if ( !IsLevelAndStill( player ) ) return false;

        var ahead = Rotation.FromYaw( player.EyeAngles.yaw ).Forward;
        // Two distances, because the player's own width keeps low walls 16 units away and rounded sandbags further
        return SurfaceBelow( player, ahead * 24f ) || SurfaceBelow( player, ahead * 36f );
    }

    static bool IsLevelAndStill( PlayerController player )
        => player.Velocity.Length <= 5f && player.EyeAngles.pitch <= 60f && player.EyeAngles.pitch >= -30f;

    static bool SurfaceBelow( PlayerController player, Vector3 ahead )
    {
        var eye = player.EyePosition;
        var over = eye + ahead;
        var box = new BBox( new Vector3( -4f, -4f, -1f ), new Vector3( 4f, 4f, 1f ) );
        if ( Trace( player, box, eye, over ).Hit ) return false;
        var below = Trace( player, box, over, over + Vector3.Down * RestDepth );
        return below.EndPosition.z > player.WorldPosition.z + CoverHeight && IsCover( below );
    }

    // Leaning the gun against the side of something too tall to lay it on
    static bool CanBraceOn( PlayerController player )
        => player.Velocity.Length <= 5f && (SurfaceBeside( player, 26f ) || SurfaceBeside( player, 42f ));

    static bool SurfaceBeside( PlayerController player, float distance )
    {
        var eye = player.EyePosition;
        var rot = player.EyeAngles.ToRotation();
        var gun = eye + rot.Forward * distance;
        // Down to the gun's height, because the large sand barriers end right at eye level
        var box = new BBox( new Vector3( -2f, -2f, -8f ), new Vector3( 2f, 2f, 2f ) );
        if ( Trace( player, box, eye, gun ).Hit ) return false;
        return IsWall( Trace( player, box, gun, gun + rot.Left * 18f ) ) || IsWall( Trace( player, box, gun, gun + rot.Right * 18f ) );
    }

    // Not the side of a slope
    static bool IsWall( SceneTraceResult tr ) => IsCover( tr ) && tr.Normal.z < 0.5f;

    static SceneTraceResult Trace( PlayerController player, BBox box, Vector3 from, Vector3 to )
        => player.Scene.Trace.Box( box, from, to ).IgnoreGameObjectHierarchy( player.GameObject ).WithoutTags( "trigger", "playerclip" ).Run();

    /// <summary>Where a bipod can stand, null if nowhere. The gun may slide along the barrel to reach a narrow sill, or be lifted onto higher cover, but its feet never hang in the air.</summary>
    /// <param name="feet">The bipod's feet seen from the eye.</param>
    public static Vector3? BipodSurface( PlayerController player, Vector3 feet )
    {
        if ( !IsLevelAndStill( player ) ) return null;

        var eye = player.EyePosition;
        var rot = player.EyeAngles.ToRotation();
        var box = new BBox( new Vector3( -1.5f, -1.5f, -0.5f ), new Vector3( 1.5f, 1.5f, 0.5f ) );
        foreach ( float slide in new[] { 0f, -5f, -10f, 5f } )
        {
            var stand = eye + rot * (feet + new Vector3( slide, 0f, 0f ));
            var over = stand + Vector3.Up * BipodLift;
            if ( Trace( player, box, eye, over ).Hit ) continue;
            var below = Trace( player, box, over, stand + Vector3.Down * BipodSlack );
            if ( IsCover( below ) && below.Normal.z > 0.7f ) return below.EndPosition + Vector3.Down * 0.5f;
        }
        return null;
    }

    /// <summary>What a bipod stood on can break or be moved.</summary>
    public static bool BipodHolds( PlayerController player, Vector3 stand )
        => player.Scene.Trace.Ray( stand + Vector3.Up * 3f, stand + Vector3.Down * BipodSlack )
            .Radius( 1.5f ).IgnoreGameObjectHierarchy( player.GameObject ).WithoutTags( "trigger", "playerclip" ).Run().Hit;
}
