/// <summary>
/// Editable attachment configuration. Attachments modify a <see cref="CwWeaponConfig"/> additively
/// or multiplicatively — design values only.
/// </summary>
public sealed class CwAttachmentConfig
{
    /// <summary>Unique over all addons, so start it with your pack's name.</summary>
    public string Id { get; set; } = "";
    /// <summary>Name of the pack it comes with: each one gets its own Q menu sub-tab. Empty shows only under All.</summary>
    public string Pack { get; set; } = "";
    /// <summary>Menu picture (.png). Empty shows a plain one.</summary>
    public string Icon { get; set; } = "";
    /// <summary>Prefab with a <see cref="CwAttachmentItem"/>, dropped from the Q menu. It must be in a .spawn list. Empty: it can't be dropped.</summary>
    public string ItemPrefab { get; set; } = "";
    public string DisplayName { get; set; } = "Attachment";
    public CwAttachmentSlot Slot { get; set; }

    public float DamageMultiplier { get; set; } = 1f;
    public float SpreadMultiplier { get; set; } = 1f;
    public float RecoilMultiplier { get; set; } = 1f;
    public float FireRateMultiplier { get; set; } = 1f;
    public float HipSpreadMultiplier { get; set; } = 1f;
    public float AimSpreadMultiplier { get; set; } = 1f;
    /// <summary>Spread added by each shot, and how far it can build up.</summary>
    public float SpreadPerShotMultiplier { get; set; } = 1f;
    public float MaxSpreadMultiplier { get; set; } = 1f;
    /// <summary>Spread added by moving.</summary>
    public float MoveSpreadMultiplier { get; set; } = 1f;
    /// <summary>Above 1 is quicker.</summary>
    public float DrawSpeedMultiplier { get; set; } = 1f;
    public float ReloadSpeedMultiplier { get; set; } = 1f;
    /// <summary>Mouse sensitivity while the gun is out.</summary>
    public float MouseSensMultiplier { get; set; } = 1f;
    /// <summary>Added to the weapon's SpeedDec.</summary>
    public float SpeedDec { get; set; }

    /// <summary>Bodygroup choices to set on the gun while mounted (barrels, stocks, rails, or hiding the stock magazine). Names a gun lacks are ignored.</summary>
    public Dictionary<string, int> BodyGroups { get; set; } = new();

    /// <summary>If greater than zero, overrides the weapon's <see cref="CwWeaponConfig.AdsFov"/>.</summary>
    public float AdsFovOverride { get; set; } = 0f;

    /// <summary>Added to <see cref="CwWeaponConfig.AimPos"/> when mounted (+X forward, +Y left, +Z up).</summary>
    public Vector3 AimPosOffset { get; set; }

    /// <summary>Added to <see cref="CwWeaponConfig.AimAng"/> when mounted.</summary>
    public Angles AimAngOffset { get; set; }

    /// <summary>Added to <see cref="CwWeaponConfig.MagazineSize"/>.</summary>
    public int MagSizeBonus { get; set; }

    public bool IsSuppressed { get; set; }
    /// <summary>Sound events the gun shoots with while this is on it, such as a barrel's. Empty keeps the gun's own. The suppressed one is used when the gun is suppressed.</summary>
    public string FireSound { get; set; } = "";
    public string SuppressedFireSound { get; set; } = "";
    /// <summary>Takes off the gun's built-in suppressor. A mounted suppressor still counts.</summary>
    public bool RemovesSuppressor { get; set; }
    public bool HasLaser { get; set; }
    /// <summary>Deploys with Use on a surface. While deployed, DeployedBodyGroups are set on the attachment's own model, or on the gun if it has none.</summary>
    public bool IsBipod { get; set; }
    /// <summary>For a bipod that is part of the gun's own model: its feet, seen from the end of the barrel. One with its own model is measured.</summary>
    public Vector3 BipodFeet { get; set; } = new( -4f, 0f, -9f );
    /// <summary>The left hand holds it, in the weapon's GripPose.</summary>
    public bool IsForegrip { get; set; }
    public Dictionary<string, int> DeployedBodyGroups { get; set; } = new();

    // --- Special ammunition (Slot = Ammo) ---
    public float VelocityMultiplier { get; set; } = 1f;
    public float PenetrationMultiplier { get; set; } = 1f;
    /// <summary>Hits per shot instead of the gun's own. 0 keeps the gun's.</summary>
    public int PelletsOverride { get; set; }
    public float PelletSpreadMultiplier { get; set; } = 1f;
    /// <summary>One heavy lump: past 50 m it keeps more of its damage than the shot it replaces.</summary>
    public bool IsSlug { get; set; }

    /// <summary>An underbarrel launcher with its own grenades. Hold Use and press aim to switch between it and the gun.</summary>
    public bool IsGrenadeLauncher { get; set; }
    public string LauncherFireSound { get; set; } = "";
    /// <summary>Empty uses LauncherFireSound.</summary>
    public string LauncherBuckshotSound { get; set; } = "";
    public string LauncherGrenadeModel { get; set; } = "";
    public List<CwTimedSound> LauncherReloadSounds { get; set; }
    public bool HidesIronSights { get; set; }

    /// <summary>Reticle image. Set it on every optic; it moves with the sight. With a name ending in "_tint.png", its white parts take the reticle colour the player picked.</summary>
    public string ReticleTexture { get; set; } = "";

    /// <summary>Reticle width in units at 100 units from the eye (CW 2.0's _reticleSize). Scopes ignore it: theirs fills the lens.</summary>
    public float ReticleSize { get; set; } = 0.6f;

    /// <summary>Above 1 makes this a scope: its lens/rt material shows a picture zoomed this many times.</summary>
    public float Magnification { get; set; } = 1f;

    /// <summary>Below Magnification on a scope with variable zoom: the mouse wheel then zooms between the two while aiming. 0 is a fixed scope.</summary>
    public float MinMagnification { get; set; }

    /// <summary>Centre of the glass in the model's own space (gun frame if there is no ModelPath), and its width and height.</summary>
    public Vector3 LensPos { get; set; }
    public Vector2 LensSize { get; set; } = new Vector2( 1f, 1f );

    /// <summary>Turns the lens/rt UVs upright: (u, v) to right in x and y, to down in z and w.</summary>
    public Vector4 LensUv { get; set; } = new Vector4( 1f, 0f, 0f, 1f );

    public float SwayMultiplier { get; set; } = 1f;

    /// <summary>Visible attachment model path (.vmdl).</summary>
    public string ModelPath { get; set; } = "";

    /// <summary>Local mesh translation (in unscaled model inches) moving rail-clamp/thread to (0,0,0).</summary>
    public Vector3 ModelOriginOffset { get; set; }

    /// <summary>Local mesh rotation aligning the attachment to +X forward, +Z up.</summary>
    public Angles ModelOriginAngles { get; set; }

    /// <summary>Default scale of this attachment model.</summary>
    public float ModelScale { get; set; } = 1f;
}
