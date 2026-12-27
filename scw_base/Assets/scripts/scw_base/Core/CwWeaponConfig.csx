/// <summary>
/// Editable configuration for a single CW weapon. One instance per weapon, registered via
/// <see cref="CwRegistry.RegisterWeapon"/>. Designers tweak these values — no base logic lives here.
/// </summary>
public sealed class CwWeaponConfig
{
    /// <summary>Unique ID. Must match the value assigned to <see cref="CwWeaponBase.ConfigId"/>.</summary>
    public string Id { get; set; } = "";

    /// <summary>Name of your weapon pack: each one gets its own Q menu sub-tab. Empty shows only under All.</summary>
    public string Pack { get; set; } = "";

    /// <summary>Q menu picture (.png). Empty shows a plain one.</summary>
    public string Icon { get; set; } = "";

    /// <summary>Player-facing display name.</summary>
    public string DisplayName { get; set; } = "Unnamed Weapon";

    /// <summary>
    /// Subtitle in the attachment menu (Assault Rifle, Pistol, Sniper Rifle). Any text works, but "Melee" has a meaning: no ammo tag,
    /// no dry fire, no aiming sounds, no quick grenade, no NPCs, and the flashlight stays usable.
    /// </summary>
    public string Category { get; set; } = "Assault Rifle";

    /// <summary>Weapon switcher slot, same as its number key. Default layout: 2 pistols, 3 rifles, snipers and heavy weapons, 4 SMGs and shotguns, 5 grenades and utility.
    /// 2 also makes it a pistol: aimed close to the body, with arms that swing while lowered.</summary>
    public int Slot { get; set; } = 3;

    public string WorldModelPath { get; set; } = "";
    /// <summary>For things without a muzzle: the middle of the item in the space of its BodyBone. The HUD tag hangs there.</summary>
    public Vector3? BodyCentre { get; set; }

    /// <summary>Hip-fire viewmodel offset (+X forward, +Y left, +Z up).</summary>
    public Vector3 HipPos { get; set; }
    public Angles HipAng { get; set; }

    /// <summary>ADS iron-sight viewmodel offset from HipPos (+X forward, +Y left, +Z up). A gun with AimPoses (see <see cref="CwPosedWeapon"/>) sets it from those.</summary>
    public Vector3 AimPos { get; set; }
    public Angles AimAng { get; set; }

    /// <summary>Sprint viewmodel offset.</summary>
    public Vector3 SprintPos { get; set; } = new Vector3( 0.4f, 0.8f, -1.1f );
    public Angles SprintAng { get; set; } = new Angles( 9f, 26f, -14f );

    /// <summary>Sideways inspection pose while the T customization menu is open. <see cref="CwPosedWeapon"/> frames the gun itself and sets both.</summary>
    public Vector3 CustomizePos { get; set; } = new Vector3( 4.2f, 2.2f, -1.6f );
    public Angles CustomizeAng { get; set; } = new Angles( 10f, 38f, -22f );

    /// <summary>Primary receiver bone name on the viewmodel where attachments anchor.</summary>
    public string BodyBone { get; set; } = "";

    /// <summary>Turns BodyBone's axes into weapon space (+X forward) for mounts and muzzle effects.</summary>
    public Angles GunFrame { get; set; }

    /// <summary>Bones of loose reload parts (a second magazine, a shell) that wait out of view. Hidden in the attachment menu, where they would show.</summary>
    public List<string> SpareMagazineBones { get; set; } = new();
    /// <summary>Bodygroup name to hide (set to choice 1) whenever an optic with HidesIronSights is mounted.</summary>
    public string HideSightsBodyGroup { get; set; } = "";

    /// <summary>Weapon-space (+X forward, +Y left, +Z up) mount coordinates relative to BodyBone.</summary>
    public Vector3 OpticMountPos { get; set; } = new Vector3( 2.0f, 0f, 2.4f );
    public Vector3 BarrelMountPos { get; set; } = new Vector3( 18.0f, 0f, 1.2f );
    public Vector3 UnderbarrelMountPos { get; set; } = new Vector3( 9.5f, 0f, -0.4f );
    public Vector3 LaserMountPos { get; set; } = new Vector3( 11.0f, 0f, 2.2f );

    /// <summary>
    /// Where an attachment sits on this gun, by attachment id, in weapon-space (+X forward, +Y left, +Z up). Without one it goes to its slot's mount above.
    /// "attachment+part" is its place while that part is on the gun too; a part in the Receiver slot goes before one in another slot.
    /// </summary>
    public Dictionary<string, CwAttachmentMount> AttachmentMounts { get; set; } = new( System.StringComparer.OrdinalIgnoreCase );

    /// <summary>How the gun is held with an underbarrel launcher. Null keeps the normal pose.</summary>
    public CwLauncherHold LauncherHold { get; set; }

    // --- Audio (.sound event paths) ---
    public string FireSound { get; set; } = "";
    public string SuppressedFireSound { get; set; } = "";
    /// <summary>The gun has a suppressor built in, until an attachment with RemovesSuppressor takes it off.</summary>
    public bool IsSuppressed { get; set; }
    public string ReloadSound { get; set; } = "";
    public string MagOutSound { get; set; } = "";
    public string MagInSound { get; set; } = "";
    public string BoltSound { get; set; } = "";
    public string DrawSound { get; set; } = "";
    public string BounceSound { get; set; } = "";
    public string ExplodeSound { get; set; } = "";

    // --- Animation sequence names ---
    public string AnimIdle { get; set; } = "idle";
    public string AnimFire { get; set; } = "shoot1";
    public List<string> AnimFireVariants { get; set; } = new();
    public string AnimReload { get; set; } = "reload";
    public string AnimReloadEmpty { get; set; } = "reload";
    public string AnimDraw { get; set; } = "draw";
    public string AnimPinPull { get; set; } = "";

    /// <summary>Loads one shell at a time with the three clips below; the magazine reload fields are then unused.</summary>
    public bool ShellReload { get; set; }
    public string AnimReloadStart { get; set; } = "start_reload";
    public string AnimInsert { get; set; } = "insert";
    public string AnimReloadEnd { get; set; } = "after_reload";

    // CW 2.0's ReloadStartTime, InsertShellTime and ReloadFinishWait, in seconds before ReloadSpeed
    public float ReloadStartTime { get; set; } = 0.5f;
    public float InsertShellTime { get; set; } = 0.5f;
    public float ReloadFinishTime { get; set; } = 0.5f;

    /// <summary>Whether a shot plays AnimFire. Most CW 2.0 guns do not: the view moves, the gun is nudged and only the bolt cycles.</summary>
    public bool HipFireAnimation { get; set; }
    public bool AimFireAnimation { get; set; }

    /// <summary>Whether the gun is nudged while aiming (CW 2.0's FullAimViewmodelRecoil, off for pistols).</summary>
    public bool AimKick { get; set; } = true;
    /// <summary>Scales the nudge (LuaVMRecoilAxisMod): x back, y sideways, z down; and pitch, yaw (sideways), roll. Zero for guns whose fire animation has it.</summary>
    public Vector3 KickPosScale { get; set; } = Vector3.One;
    public Angles KickAngScale { get; set; } = new Angles( 1f, 1f, 1f );

    /// <summary>Bolt or slide that jumps back by BoltOffset with each shot, in its parent bone's axes, and returns at BoltReturnSpeed units a second.</summary>
    public string BoltBone { get; set; } = "";
    public Vector3 BoltOffset { get; set; }
    public float BoltReturnSpeed { get; set; } = 40f;
    /// <summary>Stays back on an empty gun.</summary>
    public bool BoltHoldsOpen { get; set; }

    /// <summary>Ejection port in weapon space, like the mounts. Null throws no casings out.</summary>
    public Vector3? EjectPos { get; set; }
    /// <summary>Seconds into the firing animation at speed 1, for guns whose action is worked by hand.</summary>
    public float EjectDelay { get; set; }
    /// <summary>For revolvers: seconds into the reload at speed 1 when the empty cases drop. 0 throws one out with every shot.</summary>
    public float ReloadEjectTime { get; set; }

    // --- CW 2.0 playback speeds (1 = the clip's own frame rate) ---
    public float ReloadSpeed { get; set; } = 1f;
    public float DrawSpeed { get; set; } = 1f;
    public float FireAnimSpeed { get; set; } = 1f;

    /// <summary>Sounds by sequence name, timed in seconds at speed 1 (CW 2.0's SWEP.Sounds). A listed sequence ignores MagOut/MagIn/Bolt/DrawSound.</summary>
    public Dictionary<string, List<CwTimedSound>> AnimSounds { get; set; } = new();

    /// <summary>How far the view zooms in while aiming, in degrees: 90 is no zoom.</summary>
    public float AdsFov { get; set; } = 68f;

    public float Damage { get; set; } = 25f;
    public float HeadshotMultiplier { get; set; } = 2f;

    /// <summary>Cyclic rate of fire in rounds per minute.</summary>
    public float FireRateRpm { get; set; } = 600f;

    /// <summary>Fire modes available on the selector. Cycling with <c>B</c> walks this list.</summary>
    public List<CwFireMode> FireModes { get; set; } = new() { CwFireMode.Semi };

    /// <summary>Rounds per trigger pull when <see cref="CwFireMode.Burst"/> is active.</summary>
    public int BurstCount { get; set; } = 3;

    public int MagazineSize { get; set; } = 30;

    /// <summary>True enables the "30+1" chamber model.</summary>
    public bool Chamberable { get; set; } = true;

    public int StartingReserveAmmo { get; set; } = 90;

    /// <summary>Most spare ammunition a player carries for this gun, in magazines.</summary>
    public int MaxReserveMagazines { get; set; } = 8;

    /// <summary>Reload duration when at least one round remains in the chamber or magazine.</summary>
    public float ReloadTimeTactical { get; set; } = 2.1f;

    /// <summary>Reload duration when completely dry (rack + chamber).</summary>
    public float ReloadTimeEmpty { get; set; } = 2.6f;

    /// <summary>If true, firing throws a physics grenade instead of shooting bullets.</summary>
    public bool IsProjectile { get; set; }

    public float ProjectileFuseSeconds { get; set; } = 3f;
    public float ProjectileRadius { get; set; } = 260f;

    /// <summary>Smoke and Flash do no damage. ProjectileRadius is the smoke's size, or how far away the flash still blinds.</summary>
    public CwGrenadeEffect GrenadeEffect { get; set; } = CwGrenadeEffect.Explode;

    /// <summary>Hits per shot, each doing Damage (CW 2.0's Shots), and how far they scatter from the shot's own direction (ClumpSpread in degrees).</summary>
    public int Pellets { get; set; } = 1;
    public float PelletSpreadDegrees { get; set; }

    public float HipSpreadDegrees { get; set; } = 2f;
    public float AimSpreadDegrees { get; set; } = 0.3f;

    /// <summary>Extra spread added per shot (degrees). Recovers at <see cref="SpreadRecoveryPerSecond"/>.</summary>
    public float SpreadPerShot { get; set; } = 0.5f;
    public float MaxSpreadInc { get; set; } = 4f;
    public float SpreadRecoveryPerSecond { get; set; } = 3f;

    /// <summary>Additional spread contributed by horizontal movement speed (degrees per unit/sec).</summary>
    public float VelocitySpreadSensitivity { get; set; } = 0.008f;

    public float RecoilPitch { get; set; } = 1.2f;
    public float RecoilYaw { get; set; } = 0.5f;

    public float SwayIntensity { get; set; } = 1f;
    public float BobIntensity { get; set; } = 1f;

    /// <summary>Cartridge id from <see cref="CwAmmoConfig"/>, such as "5.56x45". Ammo boxes refill guns of their own cartridge.</summary>
    public string AmmoType { get; set; } = "";
    /// <summary>CW 2.0's MuzzleVelocity in metres per second. 0 uses the cartridge's.</summary>
    public float MuzzleVelocity { get; set; }
    /// <summary>CW 2.0's weight: units per second taken off the holder's speed.</summary>
    public float SpeedDec { get; set; }

    /// <summary>Attachments that physically clash on this gun: mounting either id takes the other off.</summary>
    public List<CwAttachmentConflict> Conflicts { get; set; } = new();
    /// <summary>Attachments that need one of the listed ones on the gun first.</summary>
    public Dictionary<string, string[]> Requires { get; set; } = new();

    /// <summary>Attachment IDs this weapon may mount.</summary>
    public List<string> AllowedAttachmentIds { get; set; } = new();

    /// <summary>Whether two attachments can't be on this gun together.</summary>
    public bool Clash( string a, string b ) => Conflicts.Any( c => (c.A == a && c.B == b) || (c.A == b && c.B == a) );
}

public sealed class CwAttachmentConflict
{
    public string A { get; set; } = "";
    public string B { get; set; } = "";
}

/// <summary>A sound played at a point in an animation.</summary>
public sealed class CwTimedSound
{
    public float Time { get; set; }
    public string Sound { get; set; } = "";
}

/// <summary>Optional per-attachment override mount in clean weapon-space (+X forward, +Y left, +Z up).</summary>
public sealed class CwAttachmentMount
{
    /// <summary>Bone to follow instead of BodyBone, such as the magazine's. LocalPos and LocalAng are then in that bone's own axes.</summary>
    public string BoneName { get; set; } = "";
    public Vector3 LocalPos { get; set; }
    public Angles LocalAng { get; set; }
    public float Scale { get; set; } = 1f;
}

/// <summary>How a weapon is held with an underbarrel launcher. Values are CW 2.0's M203HoldPos and M203Pos.</summary>
public sealed class CwLauncherHold
{
    /// <summary>The left arm's topmost bones, and how far they move in the view model's axes (+Y is forward) to hold the launcher.</summary>
    public string[] ArmBones { get; set; }
    public Vector3 ArmOffset { get; set; }
    /// <summary>Aim pose while the launcher is loaded.</summary>
    public CwAttachmentMount Aim { get; set; }
}
