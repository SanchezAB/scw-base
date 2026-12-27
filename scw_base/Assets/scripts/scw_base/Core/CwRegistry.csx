/// <summary>
/// Every weapon, attachment and cartridge. Each addon adds its own from a top-level statement, which runs on every machine at startup.
/// Registering an id again replaces what was there.
/// </summary>
public sealed class CwRegistry
{
    static readonly Dictionary<string, CwWeaponConfig> _weapons = new( System.StringComparer.OrdinalIgnoreCase );
    static readonly Dictionary<string, CwAttachmentConfig> _attachments = new( System.StringComparer.OrdinalIgnoreCase );
    static readonly Dictionary<string, CwAmmoConfig> _ammo = new( System.StringComparer.OrdinalIgnoreCase );
    static readonly HashSet<string> _warned = new();

    /// <summary>Tells a modder about a mistake in the console, each one only once.</summary>
    public static void Warn( string message )
    {
        if ( _warned.Add( message ) ) Log.Warning( $"SCW: {message}" );
    }

    /// <summary>Warns about ids in this config that nobody registered. Called when the gun is used, because by then every addon has added its own.</summary>
    public static void Check( CwWeaponConfig cfg )
    {
        if ( !string.IsNullOrEmpty( cfg.AmmoType ) && GetAmmo( cfg.AmmoType ) == null )
            Warn( $"weapon \"{cfg.Id}\" has AmmoType \"{cfg.AmmoType}\", which is not registered. It shoots with default numbers." );
        foreach ( var id in cfg.AllowedAttachmentIds )
            if ( GetAttachment( id ) == null ) Warn( $"weapon \"{cfg.Id}\" allows attachment \"{id}\", which is not registered. It is left out." );
    }

    public static void RegisterAmmo( CwAmmoConfig cfg )
    {
        if ( cfg == null || string.IsNullOrEmpty( cfg.Id ) ) return;
        _ammo[cfg.Id] = cfg;
    }

    public static CwAmmoConfig GetAmmo( string id )
        => !string.IsNullOrEmpty( id ) && _ammo.TryGetValue( id, out var a ) ? a : null;

    public static void RegisterWeapon( CwWeaponConfig cfg )
    {
        if ( cfg == null || string.IsNullOrEmpty( cfg.Id ) ) return;
        _weapons[cfg.Id] = cfg;
    }

    public static void RegisterAttachment( CwAttachmentConfig cfg )
    {
        if ( cfg == null || string.IsNullOrEmpty( cfg.Id ) ) return;
        _attachments[cfg.Id] = cfg;
    }

    public static CwWeaponConfig GetWeapon( string id )
        => !string.IsNullOrEmpty( id ) && _weapons.TryGetValue( id, out var w ) ? w : null;

    public static CwAttachmentConfig GetAttachment( string id )
        => !string.IsNullOrEmpty( id ) && _attachments.TryGetValue( id, out var a ) ? a : null;

    public static IReadOnlyCollection<CwAmmoConfig> GetAllAmmo() => _ammo.Values;
    public static IReadOnlyCollection<CwWeaponConfig> GetAllWeapons() => _weapons.Values;
    public static IReadOnlyCollection<CwAttachmentConfig> GetAllAttachments() => _attachments.Values;
}
