/// <summary>One cartridge, registered with <see cref="CwRegistry.RegisterAmmo"/>. Its size decides range and penetration, as in CW 2.0.</summary>
public sealed class CwAmmoConfig
{
    /// <summary>What <see cref="CwWeaponConfig.AmmoType"/> refers to, such as "5.56x45".</summary>
    public string Id { get; set; } = "";
    public string DisplayName { get; set; } = "";

    /// <summary>CW 2.0's BulletDiameter and CaseLength, in millimetres.</summary>
    public float BulletDiameter { get; set; } = 5.56f;
    public float CaseLength { get; set; } = 45f;

    /// <summary>Length and width of the empty case, in millimetres.</summary>
    public Vector2 Casing { get; set; } = new Vector2( 45f, 9.6f );

    /// <summary>Metres per second, for guns that do not set their own.</summary>
    public float MuzzleVelocity { get; set; } = 800f;

    /// <summary>Every this many rounds is a tracer. 0 is never.</summary>
    public int TracerEvery { get; set; } = 3;

    // CW 2.0's computeEffectiveRange, in units
    public float EffectiveRange => (CaseLength * 10f - BulletDiameter * 5f) * CwMath.UnitsPerMetre;
    /// <summary>Centimetres of concrete one bullet gets through. CwWallMaterials says how much deeper it gets into other things.</summary>
    public float Penetration { get; set; } = 3.5f;
}
