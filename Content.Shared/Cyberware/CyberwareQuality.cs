using Robust.Shared.Serialization;

namespace Content.Shared.Cyberware;

/// <summary>
/// Installation quality of a cyberimplant.
/// </summary>
[Serializable, NetSerializable]
public enum CyberwareQuality : byte
{
    Poor,
    Standard,
    High,
}

/// <summary>
/// Random quality table used when an implant is spawned without a fixed quality.
/// </summary>
[Serializable, NetSerializable]
public enum CyberwareQualityGroup : byte
{
    Auto,
    Civilian,
    Military,
    Elite,
}

public static class CyberwareQualityExtensions
{
    /// <summary>
    /// Neural load modifier. A poor installation taxes the body more; high quality gives no load discount.
    /// </summary>
    public static float LoadMultiplier(this CyberwareQuality quality)
    {
        return quality switch
        {
            CyberwareQuality.Poor => 1.15f,
            _ => 1f,
        };
    }

    /// <summary>
    /// Effect strength and duration modifier. Used by future implant effects.
    /// </summary>
    public static float EfficiencyMultiplier(this CyberwareQuality quality)
    {
        return quality switch
        {
            CyberwareQuality.Poor => 0.85f,
            CyberwareQuality.High => 1.15f,
            _ => 1f,
        };
    }

    /// <summary>
    ///     Cooldown modifier for active implants: a poor install is slower to reuse, a high one faster.
    /// </summary>
    public static float CooldownMultiplier(this CyberwareQuality quality)
    {
        return quality switch
        {
            CyberwareQuality.Poor => 1.3f,   // 35 s -> 45.5 s
            CyberwareQuality.High => 0.7f,   // 35 s -> 24.5 s
            _ => 1f,
        };
    }

    public static string LocKey(this CyberwareQuality quality)
    {
        return $"cyberware-quality-{quality.ToString().ToLowerInvariant()}";
    }
}
