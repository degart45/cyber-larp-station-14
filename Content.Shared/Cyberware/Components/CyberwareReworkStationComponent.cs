using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Implant rework station: upgrades the quality of an inserted implant by one step.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CyberwareReworkStationComponent : Component
{
    /// <summary>
    /// Item slot that holds the implant chip.
    /// </summary>
    [DataField]
    public string ImplantSlotId = "implant";

    /// <summary>
    /// Duration of the soldering DoAfter in seconds.
    /// </summary>
    [DataField]
    public float UpgradeTime = 4f;

    /// <summary>
    /// True while the soldering DoAfter is running.
    /// </summary>
    [ViewVariables]
    public bool Working;

    /// <summary>
    /// Chip that is being upgraded in the current DoAfter.
    /// </summary>
    [ViewVariables]
    public EntityUid? ActiveChip;
}

[Serializable, NetSerializable]
public enum CyberwareReworkVisuals : byte
{
    Working,
}
