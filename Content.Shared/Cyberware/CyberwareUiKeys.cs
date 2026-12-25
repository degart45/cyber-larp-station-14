using Robust.Shared.Serialization;

namespace Content.Shared.Cyberware;

[Serializable, NetSerializable]
public enum CyberwareStatusUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum CyberwareConsoleUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum CyberwareReworkStationUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum CyberwareInstallSource : byte
{
    MachineSlot,
    Hand,
}
