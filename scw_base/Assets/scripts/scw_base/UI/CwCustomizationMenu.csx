using System;
using Sandbox.UI;

/// <summary>The menu's empty space: hold left mouse to slide the gun, middle mouse to turn it, wheel to zoom. The panels on it keep their own clicks.</summary>
public sealed class CwMenuStage : Panel
{
    private bool _sliding, _turning;
    private Vector2 _last;

    protected override void OnMouseDown( MousePanelEvent e )
    {
        base.OnMouseDown( e );
        if ( e.Target != this ) return;
        _sliding = e.MouseButton == MouseButtons.Left;
        _turning = e.MouseButton == MouseButtons.Middle;
        _last = Mouse.Position;
    }

    protected override void OnMouseUp( MousePanelEvent e )
    {
        base.OnMouseUp( e );
        if ( e.MouseButton == MouseButtons.Left ) _sliding = false;
        if ( e.MouseButton == MouseButtons.Middle ) _turning = false;
    }

    public override void OnMouseWheel( Vector2 value )
    {
        if ( Children.Any( c => c.HasHovered ) ) return;
        CwWeaponBase.Shared.MenuWheel = Math.Clamp( CwWeaponBase.Shared.MenuWheel - value.y, -4f, 8f );
    }

    public override void Tick()
    {
        base.Tick();
        // Released outside the window there is no mouse up
        if ( !HasActive ) _sliding = false;
        if ( !_sliding && !_turning ) return;

        var moved = Mouse.Position - _last;
        _last = Mouse.Position;
        if ( _sliding ) CwWeaponBase.Shared.MenuPan += new Vector2( moved.x / Screen.Width, moved.y / Screen.Height );
        else
        {
            var turn = CwWeaponBase.Shared.MenuTurn + moved * ScaleFromScreen * new Vector2( 0.3f, -0.3f );
            CwWeaponBase.Shared.MenuTurn = new Vector2( turn.x, Math.Clamp( turn.y, -60f, 60f ) );
        }
    }
}

/// <summary>
/// SCW attachment customization panel toggled via <see cref="CwBinds.Menu"/> (left vertical slot stack matching reference,
/// slot picker flyout, and always-visible right weapon specs/stats card).
/// </summary>
public sealed class CwCustomizationMenu : PanelComponent
{
    private int _lastHash = int.MinValue;
    private bool _sheetLoaded;
    private CwAttachmentSlot? _selectedSlot;
    private bool _presetsTab;
    private readonly Dictionary<Panel, string> _items = new();
    private string _hovered;
    private Panel _stats;
    private Panel _effects;
    private TextEntry _nameEntry;
    private string _typedName = "";

    public static void Open( CwWeaponBase weapon )
    {
        CwWeaponBase.Shared.MenuTargetWeapon = weapon;
        CwWeaponBase.Shared.MenuIsOpen = weapon != null;
    }

    public static void Close()
    {
        CwWeaponBase.Shared.MenuIsOpen = false;
        CwWeaponBase.Shared.MenuTargetWeapon = null;
    }

    // Shared outlives a restart: a menu left open when play stopped would stay open and block aiming
    protected override void OnStart() => Close();

    protected override void OnUpdate()
    {
        if ( Panel == null ) return;

        if ( !_sheetLoaded )
        {
            Panel.StyleSheet.Load( "/scripts/scw_base/UI/cw_customization_menu.scss" );
            _sheetLoaded = true;
        }

        bool isOpen = CwWeaponBase.Shared.MenuIsOpen;
        if ( !isOpen )
        {
            _selectedSlot = null;
            _presetsTab = false;
        }

        if ( isOpen && Input.EscapePressed )
        {
            // Otherwise the game's pause menu opens too
            Input.EscapePressed = false;
            Close();
            isOpen = false;
        }

        Panel.Style.PointerEvents = isOpen ? PointerEvents.All : PointerEvents.None;

        CwWeaponBase.Shared.MenuFocus = isOpen && !_presetsTab ? _selectedSlot : null;

        var hash = ComputeHash();
        if ( hash != _lastHash )
        {
            _lastHash = hash;
            Rebuild();
        }

        UpdateHover();
    }

    private int ComputeHash()
    {
        var target = CwWeaponBase.Shared.MenuTargetWeapon;

        if ( !CwWeaponBase.Shared.MenuIsOpen || !target.IsValid() || target.Config == null ) return 0;

        var h = HashCode.Combine( 1, target.ConfigId, _selectedSlot?.ToString() ?? "", _presetsTab, target.ActiveFireMode, target.LaserColor, _colorChanges );
        h = HashCode.Combine( h, CwBinds.GetVersion() );
        h = HashCode.Combine( h, target.LauncherRound );
        foreach ( var id in target.EquippedAttachments )
            h = HashCode.Combine( h, id );
        foreach ( var id in target.Config.AllowedAttachmentIds )
            h = HashCode.Combine( h, CwAttachmentLocks.Has( Connection.Local, id ) );
        return h;
    }

    private void Rebuild()
    {
        if ( _nameEntry.IsValid() ) _typedName = _nameEntry.Text;
        Panel.DeleteChildren( true );
        _items.Clear();
        _hovered = null;
        _nameEntry = null;
        _stats = null;
        _effects = null;

        var weapon = CwWeaponBase.Shared.MenuTargetWeapon;
        if ( !CwWeaponBase.Shared.MenuIsOpen || !weapon.IsValid() || weapon.Config == null ) return;
        var cfg = weapon.Config;
        var root = Panel.AddChild<CwMenuStage>( "cw-screen" );

        var leftColumn = root.AddChild<Panel>( "cw-left-column" );
        var tabs = leftColumn.AddChild<Panel>( "cw-tabs" );
        if ( !cfg.IsProjectile )
        {
            AddTab( tabs, "ATTACHMENTS", false );
            AddTab( tabs, "PRESETS", true );
        }

        var leftGroup = leftColumn.AddChild<Panel>( "cw-left-group" );
        var left = leftGroup.AddChild<Panel>( "cw-left-panel" );

        var titleRow = left.AddChild<Panel>( "cw-title-row" );
        titleRow.AddChild<Label>( "cw-weapon-name" ).Text = cfg.DisplayName;
        var closeBtn = titleRow.AddChild<Button>( "cw-close" );
        closeBtn.Text = "×";
        closeBtn.AddEventListener( "onclick", () => Close() );
        left.AddChild<Panel>( "cw-divider-main" );
        left.AddChild<Panel>( "cw-sub-row" ).AddChild<Label>( "cw-weapon-category" ).Text = cfg.Category;

        if ( _presetsTab ) BuildPresets( left, weapon );
        else BuildSlots( leftGroup, left, weapon );

        left.AddChild<Panel>( "cw-hint-row" ).AddChild<Label>( "cw-hint-text" ).Text = cfg.IsProjectile ? KeyHint( CwBinds.Menu, "Close" )
            : KeyHint( CwBinds.Menu, "Close" ) + KeyHint( CwBinds.FireMode, "Fire Mode" ) + KeyHint( CwBinds.Laser, "Laser" );

        var right = root.AddChild<Panel>( "cw-right-panel" );
        right.AddChild<Label>( "cw-stats-title" ).Text = cfg.IsProjectile ? "GRENADE SPECIFICATIONS" : "WEAPON SPECIFICATIONS";
        right.AddChild<Panel>( "cw-divider-main" );
        _stats = right.AddChild<Panel>( "cw-stats" );
        FillStats( weapon );

        _effects = root.AddChild<Panel>( "cw-effects" );
    }

    private static string KeyHint( string bind, string text ) => CwBinds.IsSet( bind ) ? $"[{CwBinds.Label( bind )}] {text}   " : "";

    private void AddTab( Panel parent, string text, bool presets )
    {
        var tab = parent.AddChild<Button>( _presetsTab == presets ? "cw-tab selected" : "cw-tab" );
        tab.Text = text;
        tab.AddEventListener( "onclick", () =>
        {
            _presetsTab = presets;
            _selectedSlot = null;
        } );
    }

    private void BuildSlots( Panel group, Panel left, CwWeaponBase weapon )
    {
        var cfg = weapon.Config;
        var stack = left.AddChild<Panel>( "cw-slot-stack" );
        foreach ( var slot in Enum.GetValues<CwAttachmentSlot>() )
        {
            if ( AllowedAttachmentsFor( cfg, slot ).Count == 0 ) continue;

            var equipped = weapon.FindEquipped( x => x.Slot == slot );
            var picked = slot;
            var row = stack.AddChild<Button>( _selectedSlot == slot ? "cw-slot-row selected" : "cw-slot-row" );
            row.AddEventListener( "onclick", () => ToggleSlot( picked ) );

            row.AddChild<Label>( equipped != null ? "cw-slot-label equipped" : "cw-slot-label" ).Text = equipped != null ? equipped.DisplayName : slot.ToString();
            row.AddChild<Panel>( "cw-vdiv" );
            var iconBox = row.AddChild<Panel>( "cw-icon-box" );
            if ( equipped != null ) AddIcon( iconBox, equipped.Id );
            else iconBox.AddChild<Label>( "cw-icon" ).Text = "⊘";
        }

        if ( _selectedSlot == null ) return;

        var selected = _selectedSlot.Value;
        var current = weapon.FindEquipped( x => x.Slot == selected );
        var flyout = group.AddChild<Panel>( "cw-flyout" );
        flyout.AddChild<Label>( "cw-flyout-title" ).Text = selected.ToString().ToUpperInvariant();
        flyout.AddChild<Panel>( "cw-divider-sub" );
        var list = flyout.AddChild<Panel>( "cw-flyout-list" );

        var none = list.AddChild<Button>( current == null ? "cw-flyout-item active" : "cw-flyout-item" );
        none.AddChild<Label>( "cw-item-name" ).Text = "None (Factory Default)";
        none.AddChild<Label>( "cw-item-tag" ).Text = current == null ? "EQUIPPED" : "";
        var currentId = current?.Id ?? "";
        none.AddEventListener( "onclick", () => ToggleAttachment( weapon, currentId ) );
        _items[none] = "";

        foreach ( var att in AllowedAttachmentsFor( cfg, selected ) )
        {
            var attId = att.Id;
            bool isOn = current != null && string.Equals( current.Id, attId, StringComparison.OrdinalIgnoreCase );
            var item = list.AddChild<Button>( isOn ? "cw-flyout-item active" : "cw-flyout-item" );
            AddIcon( item, attId );
            var text = item.AddChild<Panel>( "cw-item-text" );
            text.AddChild<Label>( "cw-item-name" ).Text = att.DisplayName;
            AddColorTag( text, weapon, att );
            bool has = CwAttachmentLocks.Has( Connection.Local, attId );
            item.SetClass( "locked", !has );
            string needs = Needs( weapon, attId );
            item.SetClass( "blocked", needs != null );
            if ( needs != null ) text.AddChild<Label>( "cw-item-needs" ).Text = needs;
            item.AddChild<Label>( "cw-item-tag" ).Text = isOn ? "EQUIPPED" : has ? "" : "LOCKED";
            if ( needs == null )
            {
                item.AddEventListener( "onclick", () => ToggleAttachment( weapon, attId ) );
                item.AddEventListener( "onrightclick", () => CycleColor( weapon, attId ) );
            }
            _items[item] = attId;
        }
    }

    private void ToggleSlot( CwAttachmentSlot slot )
    {
        if ( _selectedSlot == slot ) _selectedSlot = null;
        else _selectedSlot = slot;
    }

    public static string IconPath( string attId ) => CwWeaponList.IconOr( CwRegistry.GetAttachment( attId )?.Icon );

    private static void AddIcon( Panel parent, string attId )
        => parent.AddChild<Panel>( "cw-sprite" ).Style.SetBackgroundImage( IconPath( attId ) );

    private static bool HasReticle( CwAttachmentConfig att )
        => !string.IsNullOrEmpty( att.ReticleTexture ) && att.Magnification <= 1f;

    private static void AddColorTag( Panel parent, CwWeaponBase weapon, CwAttachmentConfig att )
    {
        if ( att.HasLaser )
        {
            var laser = CwWeaponBase.LaserColors[CwPreferences.LaserFor( att.Id )];
            var tag = parent.AddChild<Label>( "cw-color-tag" );
            tag.Text = $"Right click: {laser.Name} laser";
            tag.Style.FontColor = laser.Color;
        }
        else if ( att.IsGrenadeLauncher && weapon.FindEquipped( x => x.Id == att.Id ) != null )
            parent.AddChild<Label>( "cw-color-tag" ).Text = $"Right click: {weapon.LauncherRound} round";
        else if ( HasReticle( att ) )
        {
            var tag = parent.AddChild<Label>( "cw-color-tag" );
            tag.Text = $"Right click: {CwPreferences.ReticleFor( att.Id )} dot";
            tag.Style.FontColor = CwPreferences.GetReticleColor( att.Id );
        }
    }

    private int _colorChanges;

    private void CycleColor( CwWeaponBase weapon, string attId )
    {
        var att = CwRegistry.GetAttachment( attId );
        if ( att == null || !weapon.IsValid() ) return;
        if ( att.IsGrenadeLauncher )
        {
            weapon.ServerCycleRound();
            return;
        }
        if ( att.HasLaser )
        {
            CwPreferences.SetLaser( att.Id, (CwPreferences.LaserFor( att.Id ) + 1) % CwWeaponBase.LaserColors.Count );
            _colorChanges++;
        }
        else if ( HasReticle( att ) )
        {
            var next = ((int)CwPreferences.ReticleFor( att.Id ) + 1) % Enum.GetValues<CwReticleColor>().Length;
            CwPreferences.SetReticle( att.Id, (CwReticleColor)next );
            _colorChanges++;
        }
    }

    private static void ToggleAttachment( CwWeaponBase weapon, string attId )
    {
        if ( !weapon.IsValid() || string.IsNullOrEmpty( attId ) ) return;
        weapon.ServerToggleAttachment( attId );
    }

    // --- Presets ---

    private void BuildPresets( Panel left, CwWeaponBase weapon )
    {
        var weaponId = weapon.ConfigId;
        var list = left.AddChild<Panel>( "cw-preset-list" );
        foreach ( var pair in CwPresets.For( weaponId ) )
        {
            var name = pair.Key;
            var ids = pair.Value;
            var row = list.AddChild<Panel>( "cw-preset-row" );
            var apply = row.AddChild<Button>( "cw-preset-name" );
            apply.Text = name;
            apply.AddEventListener( "onclick", () => PressPreset( weapon, name, ids ) );
            var delete = row.AddChild<Button>( "cw-preset-delete" );
            delete.Text = "×";
            delete.AddEventListener( "onclick", () =>
            {
                CwPresets.Delete( weaponId, name );
                _lastHash = int.MinValue;
            } );
        }

        var create = left.AddChild<Panel>( "cw-preset-create" );
        _nameEntry = create.AddChild<TextEntry>( "cw-preset-entry" );
        _nameEntry.Placeholder = "Preset name";
        _nameEntry.Text = _typedName;
        _nameEntry.AddEventListener( "onsubmit", () => CreatePreset( weapon ) );
        var save = create.AddChild<Button>( "cw-preset-save" );
        save.Text = "Create";
        save.AddEventListener( "onclick", () => CreatePreset( weapon ) );
    }

    private void CreatePreset( CwWeaponBase weapon )
    {
        var name = _nameEntry.IsValid() ? _nameEntry.Text.Trim() : "";
        if ( name.Length == 0 || !weapon.IsValid ) return;

        var ids = new List<string>();
        foreach ( var id in weapon.EquippedAttachments )
        {
            var att = CwRegistry.GetAttachment( id );
            if ( att?.HasLaser == true ) ids.Add( $"{id}#{CwPreferences.LaserFor( id )}" );
            else if ( att != null && HasReticle( att ) ) ids.Add( $"{id}#{(int)CwPreferences.ReticleFor( id )}" );
            else ids.Add( id );
        }
        CwPresets.Save( weapon.ConfigId, name, ids );

        _nameEntry.Text = "";
        _lastHash = int.MinValue;
    }

    /// <summary>Puts the preset on, or takes its attachments off again if it is the one on the gun. Then anything added by hand stays.</summary>
    private static void PressPreset( CwWeaponBase weapon, string name, List<string> saved )
    {
        if ( !weapon.IsValid() ) return;
        var offered = weapon.Config.AllowedAttachmentIds;
        var ids = saved.Select( x => x.Split( '#' )[0] ).ToList();
        // Without the parts that can't go on: not on this server, locked, or missing what they mount on
        var wanted = ids.Where( x => offered.Contains( x ) && CwRegistry.GetAttachment( x ) is { } att && CwServerRules.AllowsAttachment( att ) && CwAttachmentLocks.AllowsOn( weapon, x )
            && (!weapon.Config.Requires.TryGetValue( x, out var any ) || any.Any( y => ids.Contains( y ) )) ).ToList();
        var equipped = weapon.EquippedAttachments.Where( x => offered.Contains( x ) ).ToList();

        // By name, because two presets may share parts or differ only in colour. A gun that never had one goes by what is on it.
        bool isOn = wanted.Count > 0 && wanted.All( x => equipped.Contains( x ) )
            && (weapon.ActivePreset == name || (weapon.ActivePreset == null && equipped.Count == wanted.Count));
        weapon.ActivePreset = isOn ? null : name;
        if ( isOn )
        {
            weapon.ServerSetAttachments( equipped.Where( x => !wanted.Contains( x ) ).ToArray() );
            return;
        }

        foreach ( var entry in saved )
        {
            var parts = entry.Split( '#' );
            if ( parts.Length < 2 || !int.TryParse( parts[1], out var color ) ) continue;
            if ( CwRegistry.GetAttachment( parts[0] )?.HasLaser == true ) CwPreferences.SetLaser( parts[0], color );
            else CwPreferences.SetReticle( parts[0], (CwReticleColor)color );
        }
        weapon.ServerSetAttachments( wanted.ToArray() );
    }

    // --- Stats and the hovered attachment's effects ---

    private void UpdateHover()
    {
        string hovered = null;
        foreach ( var pair in _items )
            if ( pair.Key.IsValid() && pair.Key.HasHovered ) hovered = pair.Value;

        if ( hovered == _hovered ) return;
        _hovered = hovered;

        var weapon = CwWeaponBase.Shared.MenuTargetWeapon;
        if ( !weapon.IsValid() || !_stats.IsValid() ) return;
        FillStats( weapon );
        FillEffects( weapon );
    }

    /// <summary>What would be mounted with this attachment (or nothing) in the selected slot, clashing ones taken off.</summary>
    private List<string> IdsWith( CwWeaponBase weapon, string attId )
    {
        var ids = new List<string>();
        foreach ( var id in weapon.EquippedAttachments )
            if ( CwRegistry.GetAttachment( id )?.Slot != _selectedSlot && !weapon.Config.Clash( id, attId ) ) ids.Add( id );
        if ( !string.IsNullOrEmpty( attId ) ) ids.Add( attId );
        return ids;
    }

    private void FillStats( CwWeaponBase weapon )
    {
        _stats.DeleteChildren( true );
        if ( weapon.Config.IsProjectile )
        {
            FillGrenadeStats( weapon.Config );
            return;
        }

        var factory = CwStatLine.From( weapon.ComputeEffectiveStats( new List<string>() ) );
        var current = CwStatLine.From( weapon.ComputeEffectiveStats() );
        var preview = _hovered == null ? null : CwStatLine.From( weapon.ComputeEffectiveStats( IdsWith( weapon, _hovered ) ) );

        for ( int i = 0; i < current.Count; i++ )
        {
            var line = current[i];
            // Shotguns keep these with slugs in, so the preview can show the change
            if ( weapon.Config.Pellets <= 1 && line.Name.StartsWith( "Pellet" ) ) continue;
            var row = _stats.AddChild<Panel>( "cw-stat-row" );
            row.AddChild<Label>( "cw-stat-name" ).Text = line.Name;
            row.AddChild<Label>( "cw-stat-val" ).Text = line.Text;

            float delta = line.Value - factory[i].Value;
            var change = row.AddChild<Label>( line.IsBetterThan( factory[i] ) ? "cw-delta pos" : "cw-delta neg" );
            change.Text = !line.IsFlag && MathF.Abs( delta ) >= 0.005f ? $"({(delta > 0f ? "+" : "")}{delta:0.##})" : "";

            if ( preview == null ) continue;
            var next = preview[i];
            bool same = MathF.Abs( next.Value - line.Value ) <= 0.001f;
            var after = row.AddChild<Label>( same ? "cw-preview" : next.IsBetterThan( line ) ? "cw-preview pos" : "cw-preview neg" );
            after.Text = $"→ {next.Text}";
        }

        var cfg = weapon.Config;
        AddStat( "Spread recovery", $"{cfg.SpreadRecoveryPerSecond:0.##}°/s" );
        AddStat( "Spare rounds", $"{CwServerRules.SpareAtSpawn( cfg )}" );
        AddStat( "Caliber", CwRegistry.GetAmmo( cfg.AmmoType )?.DisplayName ?? "-" );
        AddStat( "Fire modes", string.Join( " / ", cfg.FireModes ) );
    }

    private void FillGrenadeStats( CwWeaponConfig cfg )
    {
        if ( cfg.GrenadeEffect == CwGrenadeEffect.Flash )
        {
            AddStat( "Always blinds within", Metres( CwGrenadeEffects.FullFlashDistance ) );
            AddStat( "Blinds for up to", $"{CwGrenadeEffects.LongestFlash * CwServerRules.Get( CwServerRules.FlashTime ):0.0} s" );
            AddStat( "Range", Metres( cfg.ProjectileRadius ) );
        }
        else if ( cfg.GrenadeEffect == CwGrenadeEffect.Smoke )
        {
            AddStat( "Cloud radius", Metres( cfg.ProjectileRadius ) );
            AddStat( "Weight slowdown", $"{cfg.SpeedDec:0}" );
            AddStat( "Smoke lasts", $"{CwGrenadeEffects.SmokeSeconds * CwServerRules.Get( CwServerRules.SmokeTime ):0} s" );
        }
        else
        {
            AddStat( "Damage", $"{cfg.Damage:0}" );
            AddStat( "Blast range", Metres( cfg.ProjectileRadius ) );
        }
        AddStat( "Fuse", $"{cfg.ProjectileFuseSeconds:0.#} s" );
    }

    private static string Metres( float units ) => $"{units / CwMath.UnitsPerMetre:0} m";

    private void AddStat( string name, string value )
    {
        var row = _stats.AddChild<Panel>( "cw-stat-row" );
        row.AddChild<Label>( "cw-stat-name" ).Text = name;
        row.AddChild<Label>( "cw-stat-val wide" ).Text = value;
    }

    // The box stays up to fade out, so it is only refilled when another attachment is hovered
    private void FillEffects( CwWeaponBase weapon )
    {
        var att = CwRegistry.GetAttachment( _hovered ?? "" );
        _effects.SetClass( "show", att != null );
        if ( att == null ) return;

        _effects.SetClass( "on", weapon.EquippedAttachments.Contains( att.Id ) );
        _effects.DeleteChildren( true );
        _effects.AddChild<Label>( "cw-effects-title" ).Text = att.DisplayName;

        var ids = IdsWith( weapon, null );
        var without = CwStatLine.From( weapon.ComputeEffectiveStats( ids ) );
        ids.Add( att.Id );
        var with = CwStatLine.From( weapon.ComputeEffectiveStats( ids ) );
        var positives = new List<string>();
        var negatives = new List<string>();
        for ( int i = 0; i < with.Count; i++ )
        {
            float delta = with[i].Value - without[i].Value;
            if ( MathF.Abs( delta ) <= 0.001f ) continue;

            var text = with[i].IsFlag ? $"{with[i].Name}: {with[i].Text}"
                : without[i].Value != 0f ? $"{with[i].Name} {(delta > 0f ? "+" : "")}{delta / without[i].Value * 100f:0}%"
                : $"{with[i].Name} {with[i].Text}";
            (with[i].IsBetterThan( without[i] ) ? positives : negatives).Add( text );
        }
        if ( !CwAttachmentLocks.Has( Connection.Local, att.Id ) ) negatives.Add( "Locked: drop it from the SCW tab in the Q menu and pick it up" );
        if ( att.IsGrenadeLauncher ) positives.Add( "Underbarrel grenade launcher" );
        if ( att.IsBipod ) positives.Add( CwBinds.IsSet( CwBinds.Bipod ) ? $"Bipod: press {CwBinds.Label( CwBinds.Bipod )} on a surface" : "Bipod: has no key, see Controls in the Q menu" );
        if ( att.MinMagnification > 0f ) positives.Add( $"Zoom {att.MinMagnification:0.#}x to {att.Magnification:0.#}x ({CwBinds.Label( CwBinds.ZoomIn )}, {CwBinds.Label( CwBinds.ZoomOut )})" );
        foreach ( var id in weapon.EquippedAttachments )
            if ( weapon.Config.Clash( id, att.Id ) ) negatives.Add( $"Takes off the {CwRegistry.GetAttachment( id )?.DisplayName}" );

        foreach ( var text in positives ) _effects.AddChild<Label>( "cw-effect pos" ).Text = "✓  " + text;
        foreach ( var text in negatives ) _effects.AddChild<Label>( "cw-effect neg" ).Text = "✕  " + text;
        if ( positives.Count + negatives.Count == 0 ) _effects.AddChild<Label>( "cw-effect" ).Text = "No stat changes";
    }

    /// <summary>What has to be fitted first, such as "Needs an optic"; null when nothing does.</summary>
    private static string Needs( CwWeaponBase weapon, string id )
    {
        if ( weapon.HasRequired( weapon.Config, id ) ) return null;
        var names = weapon.Config.Requires[id].Where( x => weapon.Config.AllowedAttachmentIds.Contains( x ) )
            // Maker names make the line too long for the row
            .Select( x => (CwRegistry.GetAttachment( x )?.DisplayName ?? x).Replace( "Schmidt & Bender ", "" ).Replace( "Aimpoint ", "" ).Replace( " 557", "" ) ).ToList();
        return names.Count > 1 ? $"Needs {string.Join( ", ", names.Take( names.Count - 1 ) )} or {names[^1]}" : $"Needs {names.FirstOrDefault()}";
    }

    private static List<CwAttachmentConfig> AllowedAttachmentsFor( CwWeaponConfig cfg, CwAttachmentSlot slot )
        => cfg.AllowedAttachmentIds.Select( x => CwRegistry.GetAttachment( x ) ).Where( x => x != null && x.Slot == slot ).ToList();
}
