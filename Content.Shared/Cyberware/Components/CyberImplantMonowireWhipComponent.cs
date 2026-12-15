using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Monowire whip: a military arm implant that lashes a point on the ground and shocks everything
/// around it. The whip uses charges instead of ammunition and never occupies the hands.
/// </summary>
[RegisterComponent]
public sealed partial class CyberImplantMonowireWhipComponent : Component
{
    /// <summary>Maximum number of stored charges.</summary>
    [DataField]
    public int MaxCharges = 6;

    /// <summary>Maximum targeting distance in tiles.</summary>
    [DataField]
    public float Range = 4f;

    /// <summary>Radius of the strike in tiles.</summary>
    [DataField]
    public float Radius = 1f;

    /// <summary>Telegraph time before the strike lands.</summary>
    [DataField]
    public float TelegraphDelay = 0.5f;

    /// <summary>Stamina damage dealt to every target.</summary>
    [DataField]
    public float StaminaDamage = 21f;

    [DataField]
    public float PoorHeatDamage = 5f;

    [DataField]
    public float StandardHeatDamage = 8f;

    [DataField]
    public float HighHeatDamage = 11f;

    [DataField]
    public float OverclockedHeatDamage = 15f;

    /// <summary>Neural load ratio that counts as cyberpsychosis and unlocks the overclocked stats.</summary>
    [DataField]
    public float OverclockedLoadRatio = 0.8f;

    [DataField]
    public float PoorCooldown = 3f;

    [DataField]
    public float StandardCooldown = 3f;

    [DataField]
    public float HighCooldown = 2.5f;

    [DataField]
    public float OverclockedCooldown = 1.5f;

    [DataField]
    public float PoorRecharge = 10f;

    [DataField]
    public float StandardRecharge = 8f;

    [DataField]
    public float HighRecharge = 6f;

    [DataField]
    public float OverclockedRecharge = 4f;

    /// <summary>Stored charges. Server side only.</summary>
    public int Charges;

    /// <summary>Charges are restored to full when the implant is installed.</summary>
    public new bool Initialized;

    /// <summary>Next time one charge is restored. Server side only.</summary>
    public TimeSpan NextCharge;
}
