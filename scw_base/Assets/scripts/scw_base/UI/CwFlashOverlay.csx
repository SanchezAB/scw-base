using Sandbox.UI;

/// <summary>What a flash grenade does to this player's screen and ears.</summary>
public sealed class CwFlashOverlay : PanelComponent
{
    // Shared outlives a restart but the game clock does not, so an old flash would blind the new game
    // In OnAwake, because a flash may be what creates this and OnStart would wipe it a frame later
    protected override void OnAwake()
    {
        CwWeaponBase.Shared.FlashUntil = 0f;
        CwWeaponBase.Shared.FlashWhiteUntil = 0f;
    }

    protected override void OnDestroy()
    {
        CwGrenadeEffects.StopBlast();
        CwGrenadeEffects.StopMuffle();
    }

    protected override void OnUpdate()
    {
        if ( Panel == null ) return;

        CwGrenadeEffects.UpdateMuffle();

        float flash = CwGrenadeEffects.FlashAmount();
        Panel.Style.Position = PositionMode.Absolute;
        Panel.Style.Width = Length.Percent( 100f );
        Panel.Style.Height = Length.Percent( 100f );
        Panel.Style.PointerEvents = PointerEvents.None;
        Panel.Style.BackgroundColor = Color.White.WithAlpha( flash );
        // The afterimage shows as the white starts to go
        Panel.Style.BackgroundImage = flash > 0f ? CwWeaponBase.Shared.FlashPicture : null;
        Panel.Style.BackgroundSizeX = Length.Percent( 100f );
        Panel.Style.BackgroundSizeY = Length.Percent( 100f );
        Panel.Style.BackgroundTint = Color.White.WithAlpha( MathF.Min( 1f, (1f - flash) * 5f ) * flash * 0.6f );
    }
}
