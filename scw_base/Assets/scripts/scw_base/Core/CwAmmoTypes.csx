/// <summary>
/// The cartridges that come with the base (sizes from CW 2.0). Each has its own ammo can.
/// </summary>
public static class CwAmmoTypes
{
    public static readonly List<CwAmmoConfig> All = new()
    {
        new() { Id = "5.45x39", DisplayName = "5.45×39 mm", BulletDiameter = 5.45f, CaseLength = 39f, Casing = new Vector2( 39f, 10f ), Penetration = 3.5f, MuzzleVelocity = 880f },
        new() { Id = "5.56x45", DisplayName = "5.56×45 mm NATO", BulletDiameter = 5.56f, CaseLength = 45f, Casing = new Vector2( 45f, 9.6f ), Penetration = 3.5f, MuzzleVelocity = 880f },
        new() { Id = "7.62x39", DisplayName = "7.62×39 mm", BulletDiameter = 7.62f, CaseLength = 39f, Casing = new Vector2( 39f, 11.35f ), Penetration = 5f, MuzzleVelocity = 880f },
        new() { Id = "7.62x51", DisplayName = "7.62×51 mm NATO", BulletDiameter = 7.62f, CaseLength = 51f, Casing = new Vector2( 51f, 11.9f ), Penetration = 6f, MuzzleVelocity = 800f },
        new() { Id = "7.62x54r", DisplayName = "7.62×54 mmR", BulletDiameter = 7.62f, CaseLength = 54f, Casing = new Vector2( 54f, 12.4f ), Penetration = 6.5f, MuzzleVelocity = 880f },
        new() { Id = "338", DisplayName = ".338 Lapua Magnum", BulletDiameter = 8.58f, CaseLength = 69.2f, Casing = new Vector2( 69.2f, 14.9f ), Penetration = 10f, MuzzleVelocity = 936f },
        new() { Id = "9x39", DisplayName = "9×39 mm", BulletDiameter = 9f, CaseLength = 39f, Casing = new Vector2( 39f, 11.35f ), Penetration = 4f, MuzzleVelocity = 292f },
        new() { Id = "9x19", DisplayName = "9×19 mm Parabellum", BulletDiameter = 9f, CaseLength = 19f, Casing = new Vector2( 19f, 9.9f ), Penetration = 2f, MuzzleVelocity = 400f },
        new() { Id = "9x18", DisplayName = "9×18 mm Makarov", BulletDiameter = 9f, CaseLength = 18f, Casing = new Vector2( 18f, 9.95f ), Penetration = 1.5f, MuzzleVelocity = 315f },
        new() { Id = "9x17", DisplayName = ".380 ACP", BulletDiameter = 9f, CaseLength = 17f, Casing = new Vector2( 17f, 9.5f ), Penetration = 1.3f, MuzzleVelocity = 298f },
        new() { Id = "4.6x30", DisplayName = "4.6×30 mm", BulletDiameter = 4.6f, CaseLength = 30f, Casing = new Vector2( 30f, 8f ), Penetration = 2.5f, MuzzleVelocity = 750f },
        new() { Id = "5.7x28", DisplayName = "5.7×28 mm", BulletDiameter = 5.7f, CaseLength = 28f, Casing = new Vector2( 28f, 7.9f ), Penetration = 2.5f, MuzzleVelocity = 520f },
        new() { Id = "44", DisplayName = ".44 Magnum", BulletDiameter = 10.9f, CaseLength = 32.6f, Casing = new Vector2( 32.6f, 11.6f ), Penetration = 3f, MuzzleVelocity = 414f },
        new() { Id = "45acp", DisplayName = ".45 ACP", BulletDiameter = 11.5f, CaseLength = 22.8f, Casing = new Vector2( 22.8f, 12.1f ), Penetration = 1.8f, MuzzleVelocity = 285f },
        new() { Id = "50ae", DisplayName = ".50 AE", BulletDiameter = 12.7f, CaseLength = 32.6f, Casing = new Vector2( 32.6f, 13.9f ), Penetration = 3f, MuzzleVelocity = 470f },
        new() { Id = "12g", DisplayName = "12 Gauge", BulletDiameter = 5f, CaseLength = 10f, Casing = new Vector2( 65f, 22f ), Penetration = 1.2f, MuzzleVelocity = 381f },
    };
}
