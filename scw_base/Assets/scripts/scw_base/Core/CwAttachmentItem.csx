/// <summary>
/// An attachment lying in the world. Press Use on it to get it, see <see cref="CwAttachmentLocks"/>. Someone who can
/// already mount it leaves it there. Its prefab is the attachment's ItemPrefab.
/// </summary>
public sealed class CwAttachmentItem : Component, Component.IPressable
{
    [Property, Sync( SyncFlags.FromHost )] public string AttachmentId { get; set; } = "";

    private bool _taken;

    protected override void OnAwake()
    {
        // The attachment models have no collision of their own
        var box = Components.Get<BoxCollider>( FindMode.EverythingInSelfAndDescendants );
        var renderer = Components.Get<ModelRenderer>( FindMode.EverythingInSelfAndDescendants );
        var model = renderer?.Model;
        if ( box == null || model == null ) return;
        box.Center = model.Bounds.Center;
        box.Scale = model.Bounds.Size;
        // Their origin is the gun's, up to a foot away; the spawner already took care of the height
        box.GameObject.LocalPosition = -(model.Bounds.Center * box.GameObject.LocalScale).WithZ( 0f );
        // A launcher has a first-person hand in its model
        if ( CwRegistry.GetAttachment( AttachmentId )?.IsGrenadeLauncher == true ) renderer.SetBodyGroup( "hands", 0 );
    }

    protected override void OnStart()
    {
        CwAmmoBoxHud.Ensure( Scene );
        if ( CwRegistry.GetAttachment( AttachmentId ) == null ) CwRegistry.Warn( $"item \"{GameObject.Name}\" has AttachmentId \"{AttachmentId}\", which is not registered." );
    }

    public bool CanPress( Component.IPressable.Event e ) => !CwAttachmentLocks.Has( Connection.Local, AttachmentId );

    public bool Press( Component.IPressable.Event e )
    {
        Take();
        return true;
    }

    [Rpc.Host]
    private void Take()
    {
        var caller = Rpc.Caller;
        var player = Player.FindForConnection( caller );
        if ( _taken || player == null || player.WorldPosition.Distance( WorldPosition ) > CwAmmoBox.Reach ) return;
        if ( CwAttachmentLocks.Has( caller, AttachmentId ) ) return;

        _taken = true;
        CwAttachmentLocks.Grant( caller, AttachmentId );
        using ( Rpc.FilterInclude( caller ) ) Took( AttachmentId, TagPoint( GameObject ) );
        GameObject.Destroy();
    }

    // Static, because the item itself is gone by the time the tag shows it
    [Rpc.Broadcast]
    private static void Took( string id, Vector3 at )
    {
        if ( Rpc.Caller != null && !Rpc.Caller.IsHost ) return;
        CwAmmoBox.Shared.TookId = id;
        CwAmmoBox.Shared.TookFrom = at;
        CwAmmoBox.Shared.TookAt = Time.Now;
    }

    /// <summary>Where the tag of a box or an attachment goes.</summary>
    public static Vector3 TagPoint( GameObject go )
    {
        var bounds = go.GetBounds();
        return bounds.Center.WithZ( bounds.Maxs.z + 6f );
    }
}
