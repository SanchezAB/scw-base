using System;
using Sandbox.UI;

/// <summary>
/// The Attachments page of the SCW tab in the Q menu. Click an attachment to drop it where you look, as a
/// <see cref="CwAttachmentItem"/> to pick up; admins right-click one to
/// lock or unlock it. The host checks both, see <see cref="CwAttachmentLocks"/>.
/// </summary>
public sealed class CwAttachmentList : Panel
{
    private readonly Dictionary<string, Panel> _tiles = new();
    private readonly Dictionary<string, Label> _tags = new();
    private int _settling = 5;

    public static List<string> Packs()
    {
        var packs = new List<string>();
        foreach ( var att in CwAttachmentLocks.Lockable() )
            if ( att.Pack != "" && !packs.Contains( att.Pack ) ) packs.Add( att.Pack );
        return packs;
    }

    /// <param name="pack">Only this pack's attachments, or null for all of them.</param>
    public CwAttachmentList( string pack = null )
    {
        CwWeaponList.MakeGrid( this );
        CwWeaponList.RequestReady();
        StyleSheet.Load( "/scripts/scw_base/UI/cw_attachment_list.scss" );

        var hint = AddChild<Label>( "cw-att-hint" );
        hint.Text = "Click an attachment to drop it where you look, then press Use on it to get it.";
        if ( CwServerRules.IsAdmin( Connection.Local ) ) hint.Text += " Right-click any attachment to lock or unlock it for everyone.";

        var all = CwAttachmentLocks.Lockable();
        foreach ( var slot in Enum.GetValues<CwAttachmentSlot>() )
        {
            var inSlot = all.Where( a => a.Slot == slot && (pack == null || a.Pack == pack) ).OrderBy( a => a.DisplayName ).ToList();
            if ( inSlot.Count == 0 ) continue;
            AddChild<Label>( "cw-att-slot" ).Text = slot.ToString();
            foreach ( var att in inSlot ) AddTile( att );
        }
    }

    private void AddTile( CwAttachmentConfig att )
    {
        var id = att.Id;
        var tile = AddChild<Button>( "cw-att-tile" );
        tile.AddChild<Panel>( "cw-att-icon" ).Style.SetBackgroundImage( CwCustomizationMenu.IconPath( id ) );
        tile.AddChild<Label>( "cw-att-name" ).Text = att.DisplayName;
        _tags[id] = tile.AddChild<Label>( "cw-att-tag" );
        _tiles[id] = tile;
        // Several guns have a part of the same name
        tile.Tooltip = "Fits: " + string.Join( ", ", CwRegistry.GetAllWeapons().Where( w => w.AllowedAttachmentIds.Contains( id ) ).Select( w => w.DisplayName ) );
        tile.AddEventListener( "onclick", () =>
        {
            if ( !string.IsNullOrEmpty( att.ItemPrefab ) ) GameManager.Spawn( $"prefab:{att.ItemPrefab}" );
        } );
        tile.AddEventListener( "onrightclick", () =>
        {
            if ( CwServerRules.IsAdmin( Connection.Local ) ) CwAttachmentLocks.RequestLock( id, !CwAttachmentLocks.IsLocked( id ) );
        } );
    }

    public override void Tick()
    {
        base.Tick();
        // The page is taller for its first frames, and the engine's scroll anchoring then leaves it at the end
        if ( _settling > 0 && Box.Rect.Height > 0f )
        {
            _settling--;
            ScrollOffset = Vector2.Zero;
        }

        bool canTake = CwServerRules.CanUseMenu( Connection.Local );
        foreach ( var pair in _tiles )
        {
            bool locked = CwAttachmentLocks.IsLocked( pair.Key );
            bool has = CwAttachmentLocks.Has( Connection.Local, pair.Key );
            pair.Value.SetClass( "locked", !has );
            pair.Value.SetClass( "owned", locked && has );
            _tags[pair.Key].Text = !locked ? "" : has ? "UNLOCKED" : canTake ? "LOCKED" : "LOCKED (ADMINS ONLY)";
        }
    }
}
