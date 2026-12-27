using Sandbox.UI;

/// <summary>
/// The only place SCW weapons are offered in the Q menu. They have no <c>.sent</c> files on purpose,
/// which keeps them out of Sandbox's own Weapons and Entities tabs. Any <c>weapons/*.prefab</c> that
/// carries a <see cref="CwWeaponBase"/> is listed automatically.
/// </summary>
[Title( "Sanchez's Customizable Base" ), Order( 2015 ), Icon( "target" )]
public sealed class CwSpawnMenuPage : BaseSpawnMenu
{
    protected override void Rebuild()
    {
        AddOption( "apps", "All SCW Weapons", () => new CwWeaponList() );
        foreach ( var pack in CwWeaponList.Packs() )
            AddOption( "target", $"{pack} Weapons", () => new CwWeaponList( pack ) );
        AddOption( "inventory_2", "Ammunition", () => new CwAmmoList() );
        AddOption( "extension", "All Attachments", () => new CwAttachmentList() );
        foreach ( var pack in CwAttachmentList.Packs() )
            AddOption( "extension", $"{pack} Attachments", () => new CwAttachmentList( pack ) );
    }
}

/// <summary>Grid of SCW weapons, drawn with Sandbox's own tiles so hover and right-click work as in its menus.</summary>
public sealed class CwWeaponList : Panel
{
    /// <param name="pack">Only this pack's weapons, or null for all of them.</param>
    public CwWeaponList( string pack = null )
    {
        MakeGrid( this );
        RequestReady();

        foreach ( var path in Paths() )
        {
            var weapon = Find( path );
            if ( weapon == null || (pack != null && PackOf( weapon ) != pack) ) continue;
            AddTile( this, path, weapon.DisplayName, IconOr( weapon.Config?.Icon ) );
        }
    }

    public static List<string> Packs()
    {
        var packs = new List<string>();
        foreach ( var path in Paths() )
        {
            var weapon = Find( path );
            if ( weapon != null && PackOf( weapon ) != "" && !packs.Contains( PackOf( weapon ) ) ) packs.Add( PackOf( weapon ) );
        }
        return packs;
    }

    // ResourceLibrary is not available to .csx scripts, so list the files.
    public static List<string> Paths()
    {
        var paths = new List<string>();
        foreach ( var file in FileSystem.Mounted.FindFile( "weapons", "*.prefab*" ) )
        {
            var path = $"weapons/{file.Replace( ".prefab_c", ".prefab" )}";
            if ( path.EndsWith( ".prefab" ) && !paths.Contains( path ) ) paths.Add( path );
        }
        return paths;
    }

    private static CwWeaponBase Find( string path )
        => GameObject.GetPrefab( path )?.Components.Get<CwWeaponBase>( FindMode.EverythingInSelfAndDescendants );

    private static string PackOf( CwWeaponBase weapon ) => weapon.Config?.Pack ?? "";

    public static string IconOr( string icon ) => string.IsNullOrEmpty( icon ) ? "scw/ui/default.png" : icon;

    public static void MakeGrid( Panel grid )
    {
        grid.AddClass( "labeled-grid" );
        grid.Style.FlexWrap = Wrap.Wrap;
        grid.Style.AlignContent = Align.FlexStart;
        grid.Style.ColumnGap = 8;
        grid.Style.RowGap = 8;
        grid.Style.Padding = 12;
        grid.Style.Width = Length.Percent( 100 );
        grid.Style.Height = Length.Percent( 100 );
        grid.Style.Overflow = OverflowMode.Scroll;
    }

    // A prefab can only be spawned if a .spawn list names it, so each weapon addon ships one.
    public static void AddTile( Panel grid, string prefab, string title, string icon )
    {
        var cell = grid.AddChild<Panel>();
        cell.Style.Width = 150;
        cell.Style.Height = 150;
        cell.Style.FlexShrink = 0;
        cell.AddChild( new SpawnMenuIcon { Ident = $"prefab:{prefab}", Title = title, Icon = icon } );
    }

    // Saved server rules (admin only, no grenades) must be in force before the first spawn.
    [Rpc.Host]
    public static void RequestReady() => CwServerRules.EnsureOnHost();
}

/// <summary>The Ammunition page of the SCW tab in the Q menu.</summary>
public sealed class CwAmmoList : Panel
{
    public CwAmmoList()
    {
        CwWeaponList.MakeGrid( this );

        Add( "Large crate (100 mags)", "large", "large" );
        Add( "Large crate (infinite)", "large", "large_infinite" );
        Add( "Medium case (50 mags)", "medium", "medium" );
        Add( "Small can (5 mags)", "small", "small" );
        Add( "Grenade case (10)", "medium", "grenades" );
        // Another addon's cartridge shows here once it ships a box prefab of this name
        foreach ( var ammo in CwRegistry.GetAllAmmo() )
        {
            var prefab = $"small_{ammo.Id.Replace( ".", "_" )}";
            if ( GameObject.GetPrefab( $"scw/ammo/{prefab}.prefab" ) != null ) Add( ammo.DisplayName, "small", prefab );
        }
    }

    // Sandbox spawns it where the player looks, with undo, the remover and the server limits.
    // scw/ammo/ammo_boxes.spawn is what offers these prefabs to it.
    private void Add( string label, string icon, string prefab )
        => CwWeaponList.AddTile( this, $"scw/ammo/{prefab}.prefab", label, $"scw/ui/box_{icon}.png" );
}
