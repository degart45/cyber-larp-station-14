using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Marker on a body whose thermal optics are running. Networked, so the client can draw the
/// thermal overlay.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ActiveThermalOpticsComponent : Component
{
    /// <summary>Radius of the thermal scan in tiles.</summary>
    [DataField]
    public float Range = 9f;
}
