using Robust.Shared.Serialization;

namespace Content.Shared.Cyberware;

[Serializable, NetSerializable]
public sealed class CyberwareReworkMaterialInfo
{
    public string Material { get; set; } = string.Empty;
    public int Sheets { get; set; }
}

[Serializable, NetSerializable]
public sealed class CyberwareReworkStationBoundUserInterfaceState : BoundUserInterfaceState
{
    public List<CyberwareReworkMaterialInfo> Materials { get; }
    public bool Working { get; }
    public bool HasChip { get; }
    public string ChipName { get; }
    public CyberwareQuality Quality { get; }
    public bool IsMax { get; }
    public List<CyberwareReworkMaterialInfo> Cost { get; }
    public float SuccessChance { get; }
    public bool CanUpgrade { get; }

    public CyberwareReworkStationBoundUserInterfaceState(
        List<CyberwareReworkMaterialInfo> materials,
        bool working,
        bool hasChip,
        string chipName,
        CyberwareQuality quality,
        bool isMax,
        List<CyberwareReworkMaterialInfo> cost,
        float successChance,
        bool canUpgrade)
    {
        Materials = materials;
        Working = working;
        HasChip = hasChip;
        ChipName = chipName;
        Quality = quality;
        IsMax = isMax;
        Cost = cost;
        SuccessChance = successChance;
        CanUpgrade = canUpgrade;
    }
}

[Serializable, NetSerializable]
public sealed class CyberwareReworkEjectMessage : BoundUserInterfaceMessage
{
    public string Material { get; }
    public int Sheets { get; }

    public CyberwareReworkEjectMessage(string material, int sheets)
    {
        Material = material;
        Sheets = sheets;
    }
}

[Serializable, NetSerializable]
public sealed class CyberwareReworkUpgradeMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class CyberwareReworkEjectChipMessage : BoundUserInterfaceMessage;
