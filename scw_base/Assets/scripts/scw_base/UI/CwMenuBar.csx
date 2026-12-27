using Sandbox.UI;

/// <summary>
/// The SCW menu in the bar at the top of the C menu: the gun for the NPCs this player spawns, over whatever Sandbox's NPCs tab says.
/// <see cref="CwSpawnGate"/> hands it over. Scripts cannot set Sandbox's own choice.
/// </summary>
// A system, because it has to be in the scene before the bar is built, and that happens only once
public sealed class CwMenuBar : GameObjectSystem, IMenuBarEvent
{
    public CwMenuBar( Scene scene ) : base( scene )
    {
    }

    void IMenuBarEvent.PopulateMenuBar( IMenuBarEvent.Event e )
    {
        // Behind Client, NPCs and Server
        var menu = e.GetOrAddMenu( "SCW", 400 );
        menu.AddOption( new Menu( "NPC weapon", null ) { Enabled = false } );
        menu.AddSeparator();

        menu.AddOption( new CwNpcGunRow( "", "Default" ) );
        foreach ( var path in CwWeaponList.Paths() )
        {
            var gun = CwSpawnGate.FindNpcGun( path );
            if ( gun != null ) menu.AddOption( new CwNpcGunRow( path, gun.DisplayName ) );
        }
    }
}

/// <summary>One gun in the SCW menu, ticked while it is the picked one.</summary>
// Checks itself, because scripts cannot subscribe to Menu.AboutToShow
public sealed class CwNpcGunRow : Menu
{
    private readonly string _path;

    public CwNpcGunRow( string path, string title )
    {
        _path = path;
        // Not through the base constructor: a script class does not pass its arguments on to Menu
        Text = title;
        Clicked = () => CwSpawnGate.RequestNpcGun( _path );
    }

    public override void Tick()
    {
        base.Tick();
        Checked = CwSpawnGate.NpcGunOf( Connection.Local ) == _path;
    }
}
