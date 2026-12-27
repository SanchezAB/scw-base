/// <summary>This player's named attachment sets, per weapon, saved to <c>scw_presets.json</c>.</summary>
public sealed class CwPresets
{
    private const string FileName = "scw_presets.json";

    public static Dictionary<string, List<string>> For( string weaponId )
        => Load().TryGetValue( weaponId, out var presets ) ? presets : new();

    public static void Save( string weaponId, string name, List<string> attachments )
    {
        var all = Load();
        if ( !all.ContainsKey( weaponId ) ) all[weaponId] = new();
        all[weaponId][name] = attachments;
        FileSystem.Data.WriteJson( FileName, all );
    }

    public static void Delete( string weaponId, string name )
    {
        var all = Load();
        if ( !all.TryGetValue( weaponId, out var presets ) || !presets.Remove( name ) ) return;
        FileSystem.Data.WriteJson( FileName, all );
    }

    private static Dictionary<string, Dictionary<string, List<string>>> Load()
    {
        if ( !FileSystem.Data.FileExists( FileName ) ) return new();
        var saved = FileSystem.Data.ReadJsonOrDefault<Dictionary<string, Dictionary<string, List<string>>>>( FileName );
        if ( saved == null ) CwDataFile.KeepDamaged( FileName );
        return saved ?? new();
    }
}
