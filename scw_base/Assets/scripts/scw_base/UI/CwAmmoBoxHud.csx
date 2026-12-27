using Sandbox.UI;

/// <summary>The white tag above the box you are looking at.</summary>
public sealed class CwAmmoBoxHud : PanelComponent
{
    private const float MessageSeconds = 2f;

    private Panel _box;
    private Label _kicker, _title, _count, _message;

    public static void Ensure( Scene scene )
    {
        if ( scene.GetAllComponents<CwAmmoBoxHud>().Any() ) return;
        CwHud.NewScreen( scene, "SCW ammo box HUD" ).AddComponent<CwAmmoBoxHud>();
    }

    protected override void OnUpdate()
    {
        if ( Panel == null ) return;
        if ( _box == null ) Build();

        var seen = LookedAt();
        float sinceTook = Time.Now - CwAmmoBox.Shared.TookAt;
        bool took = seen == null && sinceTook >= 0f && sinceTook < MessageSeconds && !CwWeaponBase.Shared.MenuIsOpen && !CwHud.Shared.Hidden;
        _box.SetClass( "hidden", seen == null && !took );
        if ( seen == null && !took ) return;

        var point = took ? CwAmmoBox.Shared.TookFrom : CwAttachmentItem.TagPoint( seen.GameObject );
        var screen = Scene.Camera.PointToScreenNormal( point ) * Screen.Size * Panel.ScaleFromScreen;
        _box.Style.Left = Length.Pixels( screen.x );
        _box.Style.Top = Length.Pixels( screen.y );

        var item = seen as CwAttachmentItem;
        if ( took || item != null )
        {
            var att = CwRegistry.GetAttachment( took ? CwAmmoBox.Shared.TookId : item.AttachmentId );
            bool owned = !took && CwAttachmentLocks.Has( Connection.Local, item.AttachmentId );
            var name = (att?.DisplayName ?? "").ToUpperInvariant();
            _kicker.Text = $"ATTACHMENT  ·  {att?.Slot}".ToUpperInvariant();
            _title.Text = att?.DisplayName ?? "";
            _count.Text = "";
            _message.Text = took ? $"+{name}" : owned ? "ALREADY OWNED" : "USE: TAKE ATTACHMENT";
            _message.SetClass( "bad", owned );
            return;
        }
        var box = (CwAmmoBox)seen;

        var type = CwRegistry.GetAmmo( box.AmmoType );
        var gun = CwWeaponBase.Shared.LocalActiveWeapon;
        bool grenade = gun.IsValid() && (gun.Config is { IsProjectile: true } || gun.LauncherActive);
        string unit = box.AmmoType == CwAmmoBox.Grenades || (grenade && string.IsNullOrEmpty( box.AmmoType )) ? "GRENADES" : "MAGAZINES";
        _kicker.Text = "AMMUNITION";
        _title.Text = box.AmmoType == CwAmmoBox.Grenades ? "Grenades" : type?.DisplayName ?? "Any weapon";
        _count.Text = box.Magazines < 0 ? $"∞ {unit}" : $"{box.Magazines} {unit}";

        bool gave = CwAmmoBox.Shared.From == box && Time.Now - CwAmmoBox.Shared.GaveAt < MessageSeconds;
        bool can = gun.IsValid() && box.RoundsFor( gun, gun.ReserveAmmo, gun.LauncherActive ) > 0;
        _message.Text = gave ? (grenade ? "+1 GRENADE" : $"+{CwAmmoBox.Shared.Rounds} ROUNDS") : can ? (grenade ? "USE: TAKE 1 GRENADE" : "USE: TAKE 1 MAGAZINE") : "CAN'T TAKE AMMO";
        _message.SetClass( "bad", !gave && !can );
    }

    private Component LookedAt()
    {
        var player = Player.FindForConnection( Connection.Local );
        if ( !player.IsValid() || !Scene.Camera.IsValid() || CwWeaponBase.Shared.MenuIsOpen || CwHud.Shared.Hidden ) return null;

        var eye = player.EyeTransform;
        var trace = Scene.Trace.Ray( eye.Position, eye.Position + eye.Forward * CwAmmoBox.Reach )
            .IgnoreGameObjectHierarchy( player.GameObject ).Run();
        var hit = trace.GameObject;
        if ( hit == null ) return null;
        Component box = hit.Components.Get<CwAmmoBox>( FindMode.EverythingInSelfAndAncestors );
        return box ?? hit.Components.Get<CwAttachmentItem>( FindMode.EverythingInSelfAndAncestors );
    }

    private void Build()
    {
        Panel.StyleSheet.Load( "/scripts/scw_base/UI/cw_ammo_box.scss" );
        _box = Panel.AddChild<Panel>( "cw-box-tag" );
        _kicker = _box.AddChild<Label>( "cw-box-kicker" );
        _title = _box.AddChild<Label>( "cw-box-title" );
        _box.AddChild<Panel>( "cw-box-divider" );
        _count = _box.AddChild<Label>( "cw-box-count" );
        _message = _box.AddChild<Label>( "cw-box-message" );
    }
}
