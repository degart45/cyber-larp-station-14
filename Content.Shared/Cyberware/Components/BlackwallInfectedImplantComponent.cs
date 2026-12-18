using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Permanent Blackwall infection mark on a cyberimplant. It adds 8% neural load and stays
/// on the implant item through extraction and reinstallation.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class BlackwallInfectedImplantComponent : Component
{
    /// <summary>Neural load multiplier of an infected implant.</summary>
    [DataField]
    public float LoadMultiplier = 1.08f;
}
