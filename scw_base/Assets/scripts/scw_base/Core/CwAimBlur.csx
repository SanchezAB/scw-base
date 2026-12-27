using Sandbox.Rendering;

/// <summary>Blurs the edges of the screen while aiming down sights. Not in high ready or with a launcher, which look past the sights.</summary>
public sealed class CwAimBlur : BasePostProcess
{
    private Material _material;

    public static void Ensure( Scene scene )
    {
        if ( scene.Camera != null ) scene.Camera.GameObject.Components.GetOrCreate<CwAimBlur>();
    }

    public override void Render()
    {
        var weapon = CwWeaponBase.Shared.LocalActiveWeapon;
        if ( !CwPreferences.IsOn( "aimblur" ) || !weapon.IsValid() || weapon.IsHighReady || weapon.LauncherActive || weapon.IsBusy || CwWeaponBase.Shared.MenuIsOpen || weapon.AimBlend < 0.01f ) return;

        _material ??= Material.FromShader( "scw/shaders/cw_aim_blur.shader" );
        Attributes.Set( "Strength", weapon.AimBlend );
        // By hand, because scripts cannot use BlitMode
        var list = new CommandList( "CwAimBlur" );
        list.GrabFrameTexture( "ColorBuffer", true );
        list.Blit( _material, Attributes );
        InsertCommandList( list, Stage.AfterPostProcess, 200, "CwAimBlur" );
    }
}
