using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Temporarily disables all active cyberware abilities of the body. Set by the remote hack
/// script of the cyberdeck.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CyberwareAbilitiesLockedComponent : Component
{
    /// <summary>Time when the lockout ends.</summary>
    [DataField, AutoNetworkedField]
    public TimeSpan EndTime;
}
