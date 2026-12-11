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

public static class CyberwareQualityExtensions
{
    /// <summary>
    /// Neural load modifier. A poor installation taxes the body more, a high quality one less.
    /// </summary>
    public static float LoadMultiplier(this CyberwareQuality quality)
    {
        return quality switch
        {
            CyberwareQuality.Poor => 1.15f,
            CyberwareQuality.High => 0.85f,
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

    public static string LocKey(this CyberwareQuality quality)
    {
        return $"cyberware-quality-{quality.ToString().ToLowerInvariant()}";
    }
}
