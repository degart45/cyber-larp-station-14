using Robust.Shared.Serialization;

namespace Content.Shared.Cyberware;

[Serializable, NetSerializable]
public sealed class CyberwareSlotInfo
{
    public CyberwareZone Zone { get; set; }
    public string? ImplantPrototype { get; set; }
    public CyberwareQuality Quality { get; set; }
    public CyberwareTier Tier { get; set; }
    public float Load { get; set; }
}

[Serializable, NetSerializable]
public sealed class CyberwareImplantInfo
{
    public string Prototype { get; set; } = string.Empty;
    public CyberwareZone Zone { get; set; }
    public CyberwareTier Tier { get; set; }
    public CyberwareQuality Quality { get; set; }
    public float Load { get; set; }
}

[Serializable, NetSerializable]
public sealed class CyberwareStatusBoundUserInterfaceState : BoundUserInterfaceState
{
    public List<CyberwareSlotInfo> Slots { get; }
    public float CurrentLoad { get; }
    public float MaxLoad { get; }

    public CyberwareStatusBoundUserInterfaceState(List<CyberwareSlotInfo> slots, float currentLoad, float maxLoad)
    {
        Slots = slots;
        CurrentLoad = currentLoad;
        MaxLoad = maxLoad;
    }
}

[Serializable, NetSerializable]
public sealed class CyberwareConsoleBoundUserInterfaceState : BoundUserInterfaceState
{
    public bool HasPatient { get; }
    public string PatientName { get; }
    public float CurrentLoad { get; }
    public float MaxLoad { get; }
    public List<CyberwareSlotInfo> Slots { get; }
    public CyberwareImplantInfo? SlotImplant { get; }
    public CyberwareImplantInfo? HeldImplant { get; }
    public CyberwareInstallSource SelectedSource { get; }
    public bool RequiresSkillcheck { get; }
    public bool Emagged { get; }
    public bool SlotHasImplant { get; }

    public CyberwareConsoleBoundUserInterfaceState(
        bool hasPatient,
        string patientName,
        float currentLoad,
        float maxLoad,
        List<CyberwareSlotInfo> slots,
        CyberwareImplantInfo? slotImplant,
        CyberwareImplantInfo? heldImplant,
        CyberwareInstallSource selectedSource,
        bool requiresSkillcheck,
        bool emagged,
        bool slotHasImplant)
    {
        HasPatient = hasPatient;
        PatientName = patientName;
        CurrentLoad = currentLoad;
        MaxLoad = maxLoad;
        Slots = slots;
        SlotImplant = slotImplant;
        HeldImplant = heldImplant;
        SelectedSource = selectedSource;
        RequiresSkillcheck = requiresSkillcheck;
        Emagged = emagged;
        SlotHasImplant = slotHasImplant;
    }
}

[Serializable, NetSerializable]
public sealed class CyberwareSelectSourceMessage : BoundUserInterfaceMessage
{
    public CyberwareInstallSource Source { get; }

    public CyberwareSelectSourceMessage(CyberwareInstallSource source)
    {
        Source = source;
    }
}

[Serializable, NetSerializable]
public sealed class CyberwareInstallMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class CyberwareExtractMessage : BoundUserInterfaceMessage
{
    public CyberwareZone Zone { get; }

    public CyberwareExtractMessage(CyberwareZone zone)
    {
        Zone = zone;
    }
}

/// <summary>
/// Takes the implant out of the device's own slot and puts it in the user's hand.
/// </summary>
[Serializable, NetSerializable]
public sealed class CyberwareEjectSlotMessage : BoundUserInterfaceMessage;
