using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// A body in full cyberpsychosis: overclocked chrome, raised critical threshold and the red HUD.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ActiveCyberpsychoComponent : Component
{
    /// <summary>Total damage at which the psychosis lets go (rehabilitation).</summary>
    [DataField]
    public float CriticalThreshold = 160f;

    /// <summary>Total damage at which the overheat damage stops, so the psycho does not kill itself.</summary>
    [DataField]
    public float OverheatFloor = 100f;

    /// <summary>Damage per second while the body is below the overheat floor.</summary>
    [DataField]
    public float OverheatDamage = 0.8f;
}
