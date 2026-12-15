using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Hidden susceptibility to cyberpsychosis. Set on about a third of the crew at spawn and never
/// replicated to the client, so the player cannot see it.
/// </summary>
[RegisterComponent]
public sealed partial class CyberpsychosisSusceptibleComponent : Component
{
}
