/// <summary>
/// Empty cases on this machine only: they bounce, clink and disappear with Sandbox's own casing prefab.
/// </summary>
public static class CwCasings
{
    // CW 2.0's limit
    private const int Most = 48;
    /// <summary>Further away nobody sees them.</summary>
    public const float Range = 768f;
    static readonly List<GameObject> _all = new();

    /// <summary>Size is length and width in millimetres. Straight cases (pistol rounds) have another model than necked ones.</summary>
    public static void Throw( Transform at, Vector3 velocity, Vector2 size, bool straight )
    {
        // Sandbox's own rifle and pistol shells still have the bullet in them
        string path = size.y > 30f ? "weapons/ammo/40mm_grenade/40mm_grenade_casing.vmdl"
            : size.y > 20f ? "weapons/ammo/shotgunshell/shotgunshell.vmdl"
            : straight ? "scw/models/casings/pistol_case.vmdl"
            : "scw/models/casings/rifle_case.vmdl";
        var model = Model.Load( path );
        var prefab = GameObject.GetPrefab( "weapons/common/effects/eject_rifle.prefab" );
        if ( model == null || prefab == null ) return;

        _all.RemoveAll( x => !x.IsValid() );
        if ( _all.Count >= Most )
        {
            _all[0].Destroy();
            _all.RemoveAt( 0 );
        }

        var go = prefab.Clone( at.WithScale( 1f ) );
        go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
        _all.Add( go );

        float length = size.x / 25.4f;
        float width = size.y / 25.4f;
        var shape = go.Components.Get<CapsuleCollider>();
        shape.Radius = width * 0.5f;
        shape.Start = new Vector3( (length - width) * 0.5f, 0f, 0f );
        shape.End = -shape.Start;
        // The prefab's surface bounces like a rubber ball
        shape.Elasticity = 0.35f;

        var mesh = go.Components.Get<ModelRenderer>( FindMode.EverythingInSelfAndDescendants );
        mesh.Model = model;
        var full = model.Bounds.Size;
        var scale = new Vector3( length / full.x, width / full.y, width / full.z );
        mesh.LocalScale = scale;
        mesh.LocalPosition = -model.Bounds.Center * scale;

        var body = go.Components.Get<Rigidbody>();
        body.Velocity = velocity;
        body.AngularVelocity = Vector3.Random * 25f;
    }
}
