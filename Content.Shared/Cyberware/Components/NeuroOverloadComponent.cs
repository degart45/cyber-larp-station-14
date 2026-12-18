using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Destabilization of the neural interface while the load is above the limit without
/// neuropozyne. Networked so the client can shake the camera and paint the glitch overlay.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class NeuroOverloadComponent : Component
{
    /// <summary>Highest overload stage, used by the psychosis visuals.</summary>
    public const int MaxStage = 3;

    /// <summary>1 = tremor, 2 = hallucinations, 3 = point of no return.</summary>
    [DataField, AutoNetworkedField]
    public int Stage;

    /// <summary>
    /// Stage used only by visual effects. An active psychosis always counts as the
    /// maximum stage, even when Stage is reset to zero for the damage logic.
    /// </summary>
    public static int GetVisualStage(EntityUid uid, NeuroOverloadComponent overload, IEntityManager entManager)
    {
        return entManager.HasComponent<ActiveCyberpsychoComponent>(uid) ? MaxStage : overload.Stage;
    }
}
