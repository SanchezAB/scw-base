public sealed class CwAttachmentLocksState
{
    public CwAttachmentLocks Instance;
}

/// <summary>
/// Which attachments are locked on this server, and which players have got them. A locked attachment only mounts on the
/// gun of a player who has it. The host owns both lists and the engine sends them to every player.
/// A gamemode (a level system, a shop) uses <see cref="Grant"/>, <see cref="Revoke"/> and <see cref="Has"/>.
/// The locks are saved to <c>scw_attachment_locks.json</c>. What players have lasts until the session ends, also through
/// death and reconnecting, so a gamemode that saves progress grants again when a player joins.
/// </summary>
public sealed class CwAttachmentLocks : Component
{
    private const string FileName = "scw_attachment_locks.json";

    public static readonly CwAttachmentLocksState Shared = new();

    [Sync( SyncFlags.FromHost )] public NetDictionary<string, bool> Locked { get; set; } = new();

    /// <summary>Keys are "SteamId:attachment id".</summary>
    [Sync( SyncFlags.FromHost )] public NetDictionary<string, bool> Owned { get; set; } = new();

    protected override void OnAwake() => Shared.Instance = this;

    // --- Asking, on any machine ---

    public static bool AnyLocked() => Shared.Instance.IsValid() && Shared.Instance.Locked.Count > 0;

    public static bool IsLocked( string id ) => AnyLocked() && Shared.Instance.Locked.ContainsKey( id );

    /// <summary>Whether this player may mount it: it is not locked, or they have got it.</summary>
    public static bool Has( Connection player, string id )
        => !IsLocked( id ) || (player != null && Shared.Instance.Owned.ContainsKey( Key( player, id ) ));

    /// <summary>The same for whoever carries this gun. A gun nobody carries keeps what is on it.</summary>
    public static bool AllowsOn( CwWeaponBase weapon, string id )
    {
        if ( !IsLocked( id ) ) return true;
        var holder = weapon.Components.Get<Player>( FindMode.EverythingInSelfAndAncestors );
        return !holder.IsValid() || Has( holder.Network.Owner, id );
    }

    /// <summary>Every attachment some gun offers, which leaves out built-in ones such as the L115's own scope.</summary>
    public static List<CwAttachmentConfig> Lockable()
    {
        var offered = new HashSet<string>();
        foreach ( var weapon in CwRegistry.GetAllWeapons() )
            foreach ( var id in weapon.AllowedAttachmentIds ) offered.Add( id );

        var list = new List<CwAttachmentConfig>();
        foreach ( var att in CwRegistry.GetAllAttachments() )
            if ( offered.Contains( att.Id ) ) list.Add( att );
        return list;
    }

    // --- Host only: for a gamemode ---

    public static void Grant( Connection player, string id )
    {
        if ( !Networking.IsHost || player == null ) return;
        if ( CwRegistry.GetAttachment( id ) == null ) CwRegistry.Warn( $"CwAttachmentLocks.Grant got attachment \"{id}\", which is not registered." );
        CwServerRules.EnsureOnHost();
        Shared.Instance.Owned[Key( player, id )] = true;
    }

    /// <summary>Also takes it off the player's guns, if it is locked.</summary>
    public static void Revoke( Connection player, string id )
    {
        if ( !Networking.IsHost || player == null ) return;
        CwServerRules.EnsureOnHost();
        Shared.Instance.Owned.Remove( Key( player, id ) );
    }

    // --- Requests from the Q menu ---

    /// <summary>Admins: locks or unlocks one attachment, or all of them when <paramref name="id"/> is empty.</summary>
    [Rpc.Host]
    public static void RequestLock( string id, bool locked )
    {
        if ( !CwServerRules.IsAdmin( Rpc.Caller ?? Connection.Local ) ) return;
        CwServerRules.EnsureOnHost();

        var locks = Shared.Instance.Locked;
        foreach ( var att in Lockable() )
        {
            if ( !string.IsNullOrEmpty( id ) && att.Id != id ) continue;
            if ( locked ) locks[att.Id] = true;
            else locks.Remove( att.Id );
        }

        var saved = new List<string>();
        foreach ( var pair in locks ) saved.Add( pair.Key );
        FileSystem.Data.WriteJson( FileName, saved );
    }

    /// <summary>Host: reads the saved locks. Called once, by <see cref="CwServerRules.EnsureOnHost"/>.</summary>
    public void Load()
    {
        if ( !FileSystem.Data.FileExists( FileName ) ) return;
        var saved = FileSystem.Data.ReadJsonOrDefault<List<string>>( FileName );
        if ( saved == null ) CwDataFile.KeepDamaged( FileName );
        else foreach ( var id in saved ) Locked[id] = true;
    }

    private static string Key( Connection player, string id ) => $"{player.SteamId}:{id}";
}
