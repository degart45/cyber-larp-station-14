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
public sealed class CyberwareBiopumpSlotInfo
{
    public int Index { get; set; }
    public float Capacity { get; set; }
    public bool Filled { get; set; }
    public float Volume { get; set; }
}

[Serializable, NetSerializable]
public sealed class CyberwareStatusBoundUserInterfaceState : BoundUserInterfaceState
{
    public List<CyberwareSlotInfo> Slots { get; }
    public float CurrentLoad { get; }
    public float MaxLoad { get; }
    public List<CyberwareBiopumpSlotInfo> BiopumpSlots { get; }

    public CyberwareStatusBoundUserInterfaceState(List<CyberwareSlotInfo> slots, float currentLoad, float maxLoad, List<CyberwareBiopumpSlotInfo> biopumpSlots)
    {
        Slots = slots;
        CurrentLoad = currentLoad;
        MaxLoad = maxLoad;
        BiopumpSlots = biopumpSlots;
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

/// <summary>
/// Asks the server to insert a drug from the hand into one of the biopump's capsule slots.
/// </summary>
[Serializable, NetSerializable]
public sealed class CyberwareBiopumpSlotInsertMessage : BoundUserInterfaceMessage
{
    public int Index { get; }

    public CyberwareBiopumpSlotInsertMessage(int index)
    {
        Index = index;
    }
}

/// <summary>
/// Asks the server to take the contents of one of the biopump's capsule slots.
/// </summary>
[Serializable, NetSerializable]
public sealed class CyberwareBiopumpSlotExtractMessage : BoundUserInterfaceMessage
{
    public int Index { get; }

    public CyberwareBiopumpSlotExtractMessage(int index)
    {
        Index = index;
    }
}
