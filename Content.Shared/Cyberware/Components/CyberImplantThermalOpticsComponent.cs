using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Thermal optics: a military eye implant that highlights living things through walls for a
/// short time and protects the owner from flashes while it runs.
/// </summary>
[RegisterComponent]
public sealed partial class CyberImplantThermalOpticsComponent : Component
{
    /// <summary>Radius of the thermal scan in tiles.</summary>
    [DataField]
    public float Range = 9f;

    [DataField]
    public float Cooldown = 35f;

    [DataField]
    public float PoorDuration = 4f;

    [DataField]
    public float StandardDuration = 5f;

    [DataField]
    public float HighDuration = 6f;

    [DataField]
    public float OverclockedDuration = 7f;

    /// <summary>Neural load ratio that counts as cyberpsychosis and unlocks the overclocked stats.</summary>
    [DataField]
    public float OverclockedLoadRatio = 0.8f;
}
