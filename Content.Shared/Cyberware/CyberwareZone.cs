using Robust.Shared.Serialization;

namespace Content.Shared.Cyberware;

/// <summary>
/// Body zones that can hold a cyberimplant. One implant per zone for now.
/// </summary>
[Serializable, NetSerializable]
public enum CyberwareZone : byte
{
    Eyes,
    OperatingSystem,
    Circulatory,
    NervousSystem,
    SkeletonSkin,
    Arms,
    Legs,
    Head,
}

public static class CyberwareZoneExtensions
{
    public static string LocKey(this CyberwareZone zone)
    {
        return zone switch
        {
            CyberwareZone.OperatingSystem => "cyberware-zone-operating-system",
            CyberwareZone.NervousSystem => "cyberware-zone-nervous-system",
            CyberwareZone.SkeletonSkin => "cyberware-zone-skeleton-skin",
            _ => $"cyberware-zone-{zone.ToString().ToLowerInvariant()}",
        };
    }
}
