using Content.Shared.DoAfter;
using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// A ripperdoc terminal. Installs and extracts cyberimplants for the patient strapped to it.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CyberwareConsoleComponent : Component
{
    public const string ImplantSlotId = "implant";

    /// <summary>
    /// Highest implant tier this device may handle.
    /// </summary>
    [DataField]
    public CyberwareTier AllowedTier = CyberwareTier.Civilian;

    /// <summary>
    /// If true, only Standard quality implants are accepted.
    /// </summary>
    [DataField]
    public bool StandardOnly = true;

    /// <summary>
    /// If true, opening the terminal needs Security, Research or Medical access, or an Emag.
    /// </summary>
    [DataField]
    public bool RequiresAccess;

    [DataField]
    public LocId AccessDeniedMessage = "cyberware-console-access-denied";

    /// <summary>
    /// Server DoAfter duration for install and extract procedures in seconds.
    /// </summary>
    [DataField]
    public float ProcedureTime = 4.5f;

    /// <summary>
    /// Chance that the installed chip loses one quality step. Used by the makeshift autodoc.
    /// </summary>
    [DataField]
    public float DegradeChance;

    /// <summary>
    /// Implant source selected in the terminal UI.
    /// </summary>
    [ViewVariables]
    public CyberwareInstallSource SelectedSource = CyberwareInstallSource.MachineSlot;

    /// <summary>
    /// Last user that opened the terminal. Used to show the held implant.
    /// </summary>
    [ViewVariables]
    public EntityUid? CurrentUser;

    /// <summary>
    /// Procedure in progress. The device handles one procedure at a time.
    /// </summary>
    [ViewVariables]
    public CyberwareOperation? ActiveOperation;
}

/// <summary>
/// One install or extract procedure running on a ripperdoc terminal.
/// </summary>
public sealed class CyberwareOperation
{
    public DoAfterId? DoAfterId;
    public EntityUid Operator;
    public EntityUid Patient;
    public EntityUid? Implant;
    public CyberwareZone Zone;
    public CyberwareOperationKind Kind;
}

/// <summary>
/// Kind of procedure running on a ripperdoc terminal.
/// </summary>
public enum CyberwareOperationKind
{
    Install,
    Extract,
}
