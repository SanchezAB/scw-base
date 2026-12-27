// Example weapon for SCW Base. Copy this file, the prefab and the .spawn list, then rename every "example".
// Weapon prefabs go in Assets/weapons. It borrows the M1911 model and sounds of CW 2.0 Weapons so that it works right away: put your own paths there.

// These lines run when the addon loads, on the host and on every player.
CwRegistry.RegisterWeapon( ExamplePistol.WeaponConfig );
CwRegistry.RegisterAttachment( ExamplePistol.BigMag );

[Title( "Example Pistol" )]
public sealed class ExamplePistol : CwPosedWeapon
{
    public static readonly CwAttachmentConfig BigMag = new()
    {
        Id = "example_big_mag",
        Pack = "Example",
        DisplayName = "Big Magazine",
        Slot = CwAttachmentSlot.Magazine,
        MagSizeBonus = 5,
    };

    public static readonly CwWeaponConfig WeaponConfig = new()
    {
        Id = "example_pistol",
        Pack = "Example",
        DisplayName = "Example Pistol",
        Category = "Pistol",
        Slot = 2,
        AmmoType = "45acp",

        // Models. BodyBone is the gun's main bone; GunFrame turns its axes so that +X points forward.
        WorldModelPath = "cw2/models/weapons/m1911/m1911_w.vmdl",
        BodyBone = "body",
        GunFrame = new Angles( 0f, 0f, -90f ),
        BarrelMountPos = new Vector3( 5f, 0f, 1.44f ),

        // Animations of the view model, by sequence name
        AnimIdle = "idle1",
        AnimFire = "shoot1",
        AnimReload = "reload",
        AnimReloadEmpty = "reload",
        AnimDraw = "draw",
        HipFireAnimation = true,

        FireSound = "cw2/sounds/weapons/cw_m1911/fire.sound",
        MagOutSound = "cw2/sounds/weapons/cw_m1911/magout.sound",
        MagInSound = "cw2/sounds/weapons/cw_m1911/magin.sound",

        Damage = 24f,
        FireRateRpm = 400f,
        FireModes = new() { CwFireMode.Semi },
        MagazineSize = 7,
        StartingReserveAmmo = 42,
        ReloadTimeTactical = 1.9f,
        ReloadTimeEmpty = 2.3f,

        AllowedAttachmentIds = new() { "example_big_mag" },
    };

    // Where the gun goes when you aim: "irons", and one entry per optic id
    static readonly Dictionary<string, CwAttachmentMount> Aim = new()
    {
        ["irons"] = new() { LocalPos = new Vector3( 7.998f, 2.007f, 0.346f ), LocalAng = new Angles( -0.381f, 0f, 0f ) },
    };

    protected override CwWeaponConfig DefaultConfig => WeaponConfig;
    protected override Dictionary<string, CwAttachmentMount> AimPoses => Aim;
}
