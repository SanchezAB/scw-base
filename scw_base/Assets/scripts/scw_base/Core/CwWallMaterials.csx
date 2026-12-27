/// <summary>What bullets do to one kind of surface.</summary>
public sealed class CwWallMaterial
{
    /// <summary>Any surface whose name contains this.</summary>
    public string Name { get; set; } = "";
    /// <summary>How much deeper than into concrete a bullet gets. 2 is twice as deep.</summary>
    public float Depth { get; set; } = 1f;
    /// <summary>Whether a grazing bullet can bounce off. Soft ground, glass and flesh swallow it.</summary>
    public bool Bounces { get; set; } = true;
}

/// <summary>
/// The one table for shooting through things. How deep a cartridge gets into concrete is CwAmmoConfig.Penetration.
/// Checked against the US Army's FM 3-06.11: 7.62 mm goes through 5 cm of concrete, 13 cm of sand and 46 cm of
/// pine, and 5 cm of concrete or a brick veneer stops 5.56 mm.
/// </summary>
public static class CwWallMaterials
{
    /// <summary>The first match counts, so add yours with All.Insert( 0, ... ).</summary>
    public static readonly List<CwWallMaterial> All = new()
    {
        // Doors, barrels and containers: their collision is solid, the real thing is hollow
        new() { Name = "metal.sheet", Depth = 4f },
        new() { Name = "metal", Depth = 0.18f },
        new() { Name = "steel", Depth = 0.18f },
        new() { Name = "brick", Depth = 2f },
        new() { Name = "stone", Depth = 0.8f },
        new() { Name = "concrete", Depth = 1f },
        new() { Name = "sand", Depth = 2.2f, Bounces = false },
        new() { Name = "dirt", Depth = 3.5f, Bounces = false },
        new() { Name = "grass", Depth = 3.5f, Bounces = false },
        new() { Name = "mud", Depth = 3.5f, Bounces = false },
        new() { Name = "gravel", Depth = 2.2f, Bounces = false },
        new() { Name = "wood", Depth = 7f },
        new() { Name = "plaster", Depth = 12f, Bounces = false },
        new() { Name = "cardboard", Depth = 30f, Bounces = false },
        new() { Name = "glass", Depth = 3f, Bounces = false },
        new() { Name = "plastic", Depth = 8f },
        new() { Name = "rubber", Depth = 5f },
        new() { Name = "fabric", Depth = 30f, Bounces = false },
        new() { Name = "flesh", Depth = 10f, Bounces = false },
    };

    /// <summary>For surfaces the table does not know, as hard as concrete.</summary>
    public static readonly CwWallMaterial Unknown = new();

    public static CwWallMaterial For( Surface surface )
    {
        var name = surface?.ResourceName ?? "";
        foreach ( var material in All )
            if ( name.Contains( material.Name, StringComparison.OrdinalIgnoreCase ) ) return material;
        return Unknown;
    }
}
