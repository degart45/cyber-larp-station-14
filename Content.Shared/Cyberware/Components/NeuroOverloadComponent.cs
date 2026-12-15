using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Destabilization of the neural interface while the load is above the limit without
/// neuropozyne. Networked so the client can shake the camera and paint the glitch overlay.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class NeuroOverloadComponent : Component
{
    /// <summary>1 = tremor, 2 = hallucinations, 3 = point of no return.</summary>
    [DataField]
    public int Stage;
}
