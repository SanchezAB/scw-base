/// <summary>One row of the menu's specifications.</summary>
public sealed class CwStatLine
{
    public string Name;
    public float Value;
    public bool HigherIsBetter;
    public string Suffix = "";
    public bool IsFlag;

    public string Text => IsFlag ? (Value > 0f ? "YES" : "NO") : $"{Value:0.##}{Suffix}";

    public bool IsBetterThan( CwStatLine other ) => HigherIsBetter ? Value > other.Value : Value < other.Value;

    public static List<CwStatLine> From( CwEffectiveStats s ) => new()
    {
        new() { Name = "Damage", Value = s.Damage, HigherIsBetter = true },
        new() { Name = "Headshot damage", Value = s.HeadshotMult, HigherIsBetter = true, Suffix = "x" },
        new() { Name = "Fire rate", Value = s.Rpm, HigherIsBetter = true, Suffix = " RPM" },
        new() { Name = "Vertical recoil", Value = s.RecoilPitch },
        new() { Name = "Side recoil", Value = s.RecoilYaw },
        new() { Name = "Hip spread", Value = s.SpreadHip, Suffix = "°" },
        new() { Name = "Aim spread", Value = s.SpreadAim, Suffix = "°" },
        new() { Name = "Spread per shot", Value = s.SpreadPerShot, Suffix = "°" },
        new() { Name = "Max spread growth", Value = s.MaxSpreadInc, Suffix = "°" },
        new() { Name = "Muzzle velocity", Value = s.MuzzleVelocity, HigherIsBetter = true, Suffix = " m/s" },
        new() { Name = "Penetration", Value = s.Penetration, HigherIsBetter = true, Suffix = " cm" },
        new() { Name = "Pellets", Value = s.Pellets, HigherIsBetter = true },
        new() { Name = "Pellet spread", Value = s.PelletSpread, Suffix = "°" },
        new() { Name = "Magazine", Value = s.MagSize, HigherIsBetter = true },
        new() { Name = "Reload", Value = s.ReloadTac, Suffix = "s" },
        new() { Name = "Empty reload", Value = s.ReloadEmpty, Suffix = "s" },
        new() { Name = "Draw speed", Value = s.DrawSpeed, HigherIsBetter = true, Suffix = "x" },
        new() { Name = "Mouse sensitivity", Value = s.MouseSens, HigherIsBetter = true, Suffix = "x" },
        new() { Name = "Moving spread", Value = s.MoveSpread, Suffix = "x" },
        new() { Name = "Weight slowdown", Value = s.SpeedDec },
        new() { Name = "Aim FOV", Value = s.AdsFov, Suffix = "°" },
        new() { Name = "Scope zoom", Value = s.Magnification, HigherIsBetter = true, Suffix = "x" },
        new() { Name = "Weapon sway", Value = s.SwayMult, Suffix = "x" },
        new() { Name = "Movement bob", Value = s.BobMult, Suffix = "x" },
        new() { Name = "Suppressed", Value = s.IsSuppressed ? 1f : 0f, HigherIsBetter = true, IsFlag = true },
        new() { Name = "Laser sight", Value = s.HasLaser ? 1f : 0f, HigherIsBetter = true, IsFlag = true },
    };
}
