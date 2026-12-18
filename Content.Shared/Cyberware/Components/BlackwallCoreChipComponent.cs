using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// The Blackwall core chip installed by the "Incarnate" ability. The AI lives in the body
/// while this chip stays in its operating system slot.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class BlackwallCoreChipComponent : Component
{
}
