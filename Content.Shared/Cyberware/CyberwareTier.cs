using Robust.Shared.Serialization;

namespace Content.Shared.Cyberware;

/// <summary>
/// Clearance tier of a cyberimplant.
/// </summary>
[Serializable, NetSerializable]
public enum CyberwareTier : byte
{
    Civilian,
    Military,
}

public static class CyberwareTierExtensions
{
    public static string LocKey(this CyberwareTier tier)
    {
        return $"cyberware-tier-{tier.ToString().ToLowerInvariant()}";
    }
}
