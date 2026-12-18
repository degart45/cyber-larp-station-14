using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Marks a wearer with an installed cyberdeck. The client uses it to paint viral AI
/// silhouettes, and a future AI system can read the hack resistance from it.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CyberdeckUserComponent : Component
{
    /// <summary>Range in tiles at which the wearer sees the viral AI.</summary>
    [DataField, AutoNetworkedField]
    public float SightRange = 10f;

    /// <summary>Hacking and takeover resistance multiplier against the viral AI.</summary>
    [DataField, AutoNetworkedField]
    public float HackResistanceMultiplier = 1.35f;
}
