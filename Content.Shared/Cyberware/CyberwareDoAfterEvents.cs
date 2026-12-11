using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared.Cyberware;

[Serializable, NetSerializable]
public sealed partial class CyberwareInstallDoAfterEvent : DoAfterEvent
{
    [DataField]
    public NetEntity Console;

    [DataField]
    public NetEntity Patient;

    [DataField]
    public NetEntity Implant;

    [DataField]
    public CyberwareZone Zone;

    private CyberwareInstallDoAfterEvent()
    {
    }

    public CyberwareInstallDoAfterEvent(NetEntity console, NetEntity patient, NetEntity implant, CyberwareZone zone)
    {
        Console = console;
        Patient = patient;
        Implant = implant;
        Zone = zone;
    }

    public override DoAfterEvent Clone()
    {
        return new CyberwareInstallDoAfterEvent(Console, Patient, Implant, Zone);
    }
}

[Serializable, NetSerializable]
public sealed partial class CyberwareExtractDoAfterEvent : DoAfterEvent
{
    [DataField]
    public NetEntity Console;

    [DataField]
    public NetEntity Patient;

    [DataField]
    public CyberwareZone Zone;

    private CyberwareExtractDoAfterEvent()
    {
    }

    public CyberwareExtractDoAfterEvent(NetEntity console, NetEntity patient, CyberwareZone zone)
    {
        Console = console;
        Patient = patient;
        Zone = zone;
    }

    public override DoAfterEvent Clone()
    {
        return new CyberwareExtractDoAfterEvent(Console, Patient, Zone);
    }
}
