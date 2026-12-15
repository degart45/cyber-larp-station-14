using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Reflex dodger: a military nervous system implant that side-steps the owner around the cursor.
/// </summary>
[RegisterComponent]
public sealed partial class CyberImplantReflexDodgerComponent : Component
{
    /// <summary>Length of the dash in tiles for poor and standard installs.</summary>
    [DataField]
    public float Distance = 3f;

    /// <summary>Length of the dash in tiles for a high quality install.</summary>
    [DataField]
    public float HighDistance = 3.5f;

    /// <summary>Length of the dash in tiles while overclocked.</summary>
    [DataField]
    public float OverclockedDistance = 3.5f;

    /// <summary>Length of the dash in seconds.</summary>
    [DataField]
    public float Duration = 0.22f;

    /// <summary>How long projectiles and melee attacks are ignored.</summary>
    [DataField]
    public float IframeDuration = 0.45f;

    /// <summary>How many afterimages the client leaves behind.</summary>
    [DataField]
    public int GhostCount = 5;

    [DataField]
    public float PoorCooldown = 5f;

    [DataField]
    public float StandardCooldown = 3.5f;

    [DataField]
    public float HighCooldown = 2.5f;

    [DataField]
    public float OverclockedCooldown = 1.5f;

    /// <summary>Neural load ratio that counts as cyberpsychosis and unlocks the overclocked stats.</summary>
    [DataField]
    public float OverclockedLoadRatio = 0.8f;
}
