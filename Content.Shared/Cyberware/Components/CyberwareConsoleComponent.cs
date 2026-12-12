using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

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
    /// If true, install and extract run the ring skill check instead of finishing at once.
    /// </summary>
    [DataField]
    public bool RequiresSkillcheck;

    /// <summary>
    /// If true, opening the terminal needs Security, Research or Medical access, or an Emag.
    /// </summary>
    [DataField]
    public bool RequiresAccess;

    [DataField]
    public LocId AccessDeniedMessage = "cyberware-console-access-denied";

    [DataField]
    public float InstallTime = 2f;

    [DataField]
    public float ExtractTime = 3f;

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
