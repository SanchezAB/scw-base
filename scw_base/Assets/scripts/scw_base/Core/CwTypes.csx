/// <summary>What an underbarrel launcher fires.</summary>
public enum CwLauncherRound
{
    Explosive,
    Buckshot,
    Smoke,
}

/// <summary>Fire selector states supported by CW weapons.</summary>
public enum CwFireMode
{
    Safe,
    Semi,
    Burst,
    Auto,
}

/// <summary>Attachment categories. Each weapon may mount at most one attachment per slot.</summary>
public enum CwAttachmentSlot
{
    Optic,
    Barrel,
    Underbarrel,
    Magazine,
    Spring,
    Stock,
    Laser,
    Ammo,
    Receiver,
}

/// <summary>Where a shell-by-shell reload is.</summary>
public enum CwShellStage
{
    None,
    Insert,
    Finish,
    Pump,
}

/// <summary>What a thrown grenade does when its fuse runs out.</summary>
public enum CwGrenadeEffect
{
    Explode,
    Smoke,
    Flash,
}

public sealed class CwLaserColor
{
    public string Name { get; set; } = "";
    public Color Color { get; set; }
}
