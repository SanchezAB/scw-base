using System;
using Sandbox.UI;

/// <summary>Where a player changes SCW's keys, see <see cref="CwBinds"/>. s&box's own key settings take no entries from an addon.</summary>
[Title( "Controls" ), Group( "SCW" ), Icon( "keyboard" ), Order( -28 )]
public sealed class CwControlsPage : UtilityPage
{
    private readonly Dictionary<string, UIButton> _keys = new();
    private readonly Dictionary<string, UIButton> _kinds = new();
    private readonly Dictionary<string, Label> _notes = new();
    private int _shown = -1;

    public CwControlsPage()
    {
        StyleSheet.Load( "/scripts/scw_base/UI/cw_controls.scss" );
        AddClass( "cw-controls" );

        AddChild<Label>( "note" ).Text = "Click a key to change it, or combine keys by holding them together. The button beside it picks press, hold or double press. Shoot, aim, reload, use and sprint are changed in the game's own key settings.";
        foreach ( var bind in CwBinds.All ) AddRow( bind );

        CwResetButton.AddTo( this, "Puts every key back to its default", () => CwBinds.ResetAll() );
    }

    private void AddRow( CwBind bind )
    {
        var row = AddChild<Panel>( "list-entry" );
        var info = row.AddChild<Panel>( "list-entry-info" );
        info.AddChild<Label>( "list-entry-name" ).Text = bind.Title;
        _notes[bind.Id] = info.AddChild<Label>( "list-entry-detail" );

        var key = row.AddChild<UIButton>( "cw-key" );
        key.Tooltip = "Click to change";
        key.AddEventListener( "onclick", () => new CwKeyPrompt( key, bind ) );
        _keys[bind.Id] = key;

        var kind = row.AddChild<UIButton>( "cw-key-kind" );
        kind.Tooltip = "Press, hold or press twice";
        kind.AddEventListener( "onclick", () => CwBinds.SetKind( bind.Id, (CwPressKind)(((int)CwBinds.Kind( bind.Id ) + 1) % 3) ) );
        _kinds[bind.Id] = kind;

        AddIcon( row, "close", "No key", () => CwBinds.Clear( bind.Id ) );
        AddIcon( row, "restart_alt", "Back to default", () => CwBinds.Reset( bind.Id ) );
    }

    private static void AddIcon( Panel row, string icon, string tooltip, Action action )
    {
        var button = row.AddChild<UIButton>( "cw-key-icon" );
        button.Text = tooltip;
        button.Icon = icon;
        button.MakeIconOnly();
        button.AddEventListener( "onclick", action );
    }

    public override void Tick()
    {
        base.Tick();
        if ( _shown == CwBinds.GetVersion() ) return;
        _shown = CwBinds.GetVersion();

        foreach ( var pair in _keys )
        {
            pair.Value.Text = CwBinds.IsSet( pair.Key ) ? CwBinds.Label( pair.Key ) : "Not set";
            _kinds[pair.Key].Text = CwBinds.Kind( pair.Key ).ToString();
            _kinds[pair.Key].SetClass( "hidden", !CwBinds.CanSetKind( pair.Key ) );
            var others = CwBinds.AlsoUsedBy( pair.Key );
            _notes[pair.Key].Text = others.Count == 0 ? "" : $"Also: {string.Join( ", ", others )}";
            _notes[pair.Key].Style.Display = others.Count == 0 ? DisplayMode.None : DisplayMode.Flex;
        }
    }
}

/// <summary>Waits for the new key of one control. As a popup it holds the Q menu open once Q is let go.</summary>
public sealed class CwKeyPrompt : Popup, IKeepsMenuOpen
{
    private readonly CwBind _bind;
    private readonly Label _text;
    private bool _waiting;

    public bool KeepsMenuOpen => true;

    public CwKeyPrompt( Panel source, CwBind bind )
    {
        _bind = bind;
        SetPositioning( source, Popup.PositionMode.BelowRight, 4f );
        StyleSheet.Load( "/scripts/scw_base/UI/cw_controls.scss" );
        AddClass( "cw-key-prompt" );
        AddChild<Label>( "cw-prompt-title" ).Text = bind.Title;
        _text = AddChild<Label>( "cw-prompt-text" );
        Wait( "Press a key or a side mouse button.\nFor a combination such as E + right mouse, hold the first, press the second, then let go.\nEsc cancels." );
    }

    private void Wait( string text )
    {
        _text.Text = text;
        _waiting = true;
        Input.Keyboard.Capture( OnCaptured );
    }

    private void OnCaptured( IReadOnlyList<string> buttons )
    {
        _waiting = false;
        if ( !IsValid || IsDeleting ) return;

        if ( buttons.Count == 0 )
        {
            Delete();
            return;
        }

        var refusal = CwBinds.Refusal( buttons );
        if ( refusal != null )
        {
            Wait( $"{refusal}\nEsc cancels." );
            return;
        }

        CwBinds.Set( _bind.Id, buttons );
        var others = CwBinds.AlsoUsedBy( _bind.Id );
        if ( others.Count == 0 )
        {
            Delete();
            return;
        }

        AddClass( "warning" );
        _text.Text = $"{CwBinds.Label( _bind.Id )} is set, but it is also used by: {string.Join( ", ", others )}. Both will happen.";
        var ok = AddChild<UIButton>( "cw-prompt-ok" );
        ok.Text = "OK";
        ok.AddEventListener( "onclick", () => Delete() );
    }

    public override void OnDeleted()
    {
        if ( _waiting ) Input.Keyboard.CancelCapture();
        base.OnDeleted();
    }
}
