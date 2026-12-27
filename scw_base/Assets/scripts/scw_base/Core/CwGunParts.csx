/// <summary>Puts the visible attachments on a gun's first-person or world model, and sets its bodygroups.</summary>
public static class CwGunParts
{
    /// <summary>An object in weapon space (+X forward, +Y left, +Z up) on the gun's body bone. The mounts are measured in it.</summary>
    /// <param name="fallback">Holds the frame, unturned, when the model lacks that bone.</param>
    public static GameObject NewGunFrame( string name, SkinnedModelRenderer gun, CwWeaponConfig cfg, GameObject fallback )
    {
        var body = !string.IsNullOrEmpty( cfg.BodyBone ) ? gun.GetBoneObject( cfg.BodyBone ) : null;
        return body.IsValid()
            ? NewChild( name, body, new Transform( Vector3.Zero, cfg.GunFrame.ToRotation() ) )
            : NewChild( name, fallback, new Transform( Vector3.Zero ) );
    }

    public static GameObject NewChild( string name, GameObject parent, Transform local )
    {
        var go = new GameObject( true, name );
        go.SetParent( parent, false );
        go.LocalTransform = local;
        return go;
    }

    /// <summary>
    /// Mounts one attachment's model, in an object named after the attachment. Null if it has no model.
    /// </summary>
    public static ModelRenderer NewPart( string prefix, SkinnedModelRenderer gun, GameObject gunFrame, CwWeaponConfig cfg, CwAttachmentConfig att, bool firstPerson )
    {
        var model = string.IsNullOrEmpty( att.ModelPath ) ? null : Model.Load( att.ModelPath );
        if ( model == null ) return null;

        var mount = MountFor( cfg, att );
        var holder = NewChild( $"{prefix}{att.Id}", MountParent( gun, mount, gunFrame ), LocalMount( gun, cfg, mount ) );

        float scale = MeshScale( att, mount );
        var turn = att.ModelOriginAngles.ToRotation();
        var mesh = NewChild( $"{prefix}mesh_{att.Id}", holder, new Transform( turn * att.ModelOriginOffset * scale, turn, scale ) );

        ModelRenderer renderer = firstPerson && att.IsGrenadeLauncher ? mesh.Components.Create<SkinnedModelRenderer>() : mesh.Components.Create<ModelRenderer>();
        renderer.Model = model;
        renderer.RenderType = firstPerson ? ModelRenderer.ShadowRenderType.Off : ModelRenderer.ShadowRenderType.On;
        renderer.RenderOptions.Game = !firstPerson;
        renderer.RenderOptions.Overlay = firstPerson;
        return renderer;
    }

    static float MeshScale( CwAttachmentConfig att, CwAttachmentMount mount ) => att.ModelScale * (mount.Scale > 0.001f ? mount.Scale : 1f);

    static GameObject MountParent( SkinnedModelRenderer gun, CwAttachmentMount mount, GameObject gunFrame )
    {
        var bone = !string.IsNullOrEmpty( mount.BoneName ) ? gun.GetBoneObject( mount.BoneName ) : null;
        return bone.IsValid() ? bone : gunFrame;
    }

    /// <summary>A mount measured on the body bone, turned into weapon space for a world model that lacks that bone.</summary>
    static Transform LocalMount( SkinnedModelRenderer gun, CwWeaponConfig cfg, CwAttachmentMount mount )
    {
        var local = new Transform( mount.LocalPos, mount.LocalAng.ToRotation() );
        if ( string.IsNullOrEmpty( mount.BoneName ) || mount.BoneName != cfg.BodyBone || gun.GetBoneObject( mount.BoneName ).IsValid() ) return local;
        var turn = cfg.GunFrame.ToRotation().Inverse;
        return new Transform( turn * local.Position, turn * local.Rotation );
    }

    static CwAttachmentMount MountFor( CwWeaponConfig cfg, CwAttachmentConfig att )
    {
        if ( cfg.AttachmentMounts.TryGetValue( att.Id, out var own ) && own != null ) return own;

        var pos = Vector3.Zero;
        if ( att.HasLaser ) pos = cfg.LaserMountPos;
        else if ( att.Slot == CwAttachmentSlot.Optic ) pos = cfg.OpticMountPos;
        else if ( att.Slot == CwAttachmentSlot.Barrel ) pos = cfg.BarrelMountPos;
        else if ( att.Slot == CwAttachmentSlot.Underbarrel ) pos = cfg.UnderbarrelMountPos;
        return new CwAttachmentMount { LocalPos = pos };
    }

    public static void SetBodyGroups( SkinnedModelRenderer gun, CwWeaponBase weapon )
    {
        var cfg = weapon.Config;
        // The gun itself: a prefab can store a mask that hides it, and scripts can't read the model's default one
        gun.SetBodyGroup( "base", 0 );
        // No attachment changes the FAMAS magazine, so nothing else would turn it on
        gun.SetBodyGroup( "magazine", 0 );

        // Then back to stock for everything this gun's attachments can change, then the mounted ones
        foreach ( var id in cfg.AllowedAttachmentIds )
        {
            var att = CwRegistry.GetAttachment( id );
            if ( att == null ) continue;
            foreach ( var group in att.BodyGroups.Keys ) gun.SetBodyGroup( group, 0 );
        }

        // Iron sights or carry handle make room for a mounted optic
        if ( !string.IsNullOrEmpty( cfg.HideSightsBodyGroup ) )
            gun.SetBodyGroup( cfg.HideSightsBodyGroup, weapon.FindEquipped( x => x.HidesIronSights ) != null ? 1 : 0 );

        foreach ( var id in weapon.EquippedAttachments )
        {
            var att = CwRegistry.GetAttachment( id );
            if ( att == null ) continue;
            SetGroups( gun, att.BodyGroups );
            if ( weapon.BipodDeployed && string.IsNullOrEmpty( att.ModelPath ) ) SetGroups( gun, att.DeployedBodyGroups );
        }
    }

    public static void SetGroups( ModelRenderer renderer, Dictionary<string, int> groups )
    {
        foreach ( var pair in groups ) renderer.SetBodyGroup( pair.Key, pair.Value );
    }

    /// <summary>Where on the held gun a slot's part sits, taken from the mounts so that a new gun needs no setup. Null has nothing to see.</summary>
    public static Vector3? PartPoint( SkinnedModelRenderer gun, GameObject gunFrame, CwWeaponConfig cfg, CwAttachmentSlot slot, float length )
    {
        if ( slot == CwAttachmentSlot.Spring || slot == CwAttachmentSlot.Ammo ) return null;

        var frame = gunFrame.WorldTransform;
        var muzzle = cfg.BarrelMountPos;
        if ( slot == CwAttachmentSlot.Barrel ) return frame.PointToWorld( muzzle );
        if ( slot == CwAttachmentSlot.Magazine ) return frame.PointToWorld( muzzle + new Vector3( length * -0.55f, 0f, -4f ) );
        if ( slot == CwAttachmentSlot.Stock ) return frame.PointToWorld( muzzle + new Vector3( length * -0.85f, 0f, -2f ) );
        if ( slot == CwAttachmentSlot.Receiver ) return frame.PointToWorld( muzzle + new Vector3( length * -0.6f, 0f, -1f ) );

        foreach ( var id in cfg.AllowedAttachmentIds )
        {
            var att = CwRegistry.GetAttachment( id );
            if ( att == null || att.Slot != slot ) continue;
            var mount = MountFor( cfg, att );
            // Many models have their origin far from what is seen, so aim at the middle of the mesh
            var at = mount.LocalPos;
            var model = string.IsNullOrEmpty( att.ModelPath ) ? null : Model.Load( att.ModelPath );
            if ( model != null ) at += mount.LocalAng.ToRotation() * (att.ModelOriginAngles.ToRotation() * (att.ModelOriginOffset + model.Bounds.Center) * MeshScale( att, mount ));
            return MountParent( gun, mount, gunFrame ).WorldTransform.PointToWorld( at );
        }
        return null;
    }
}
