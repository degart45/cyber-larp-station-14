using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Subdermal armor: a civilian skin weave that softens physical damage and closes bleeding.
/// Only the server reads these fields.
/// </summary>
[RegisterComponent]
public sealed partial class SubdermalArmorComponent : Component
{
    /// <summary>Neural load ratio that counts as cyberpsychosis and removes every drawback.</summary>
    [DataField]
    public float OverclockedLoadRatio = 0.8f;

    /// <summary>Seconds between two coagulation ticks.</summary>
    [DataField]
    public float TickInterval = 2f;

    /// <summary>Movement speed multiplier for a poor install (5% slower).</summary>
    [DataField]
    public float PoorSlowMultiplier = 0.95f;

    /// <summary>Movement speed multiplier for a standard install (5% slower).</summary>
    [DataField]
    public float StandardSlowMultiplier = 0.95f;

    /// <summary>Movement speed multiplier for a high quality install (3% slower).</summary>
    [DataField]
    public float HighSlowMultiplier = 0.97f;

    /// <summary>Movement speed multiplier while overclocked (no penalty).</summary>
    [DataField]
    public float OverclockedSlowMultiplier = 1f;

    /// <summary>Incoming physical and heat damage multiplier for a poor install.</summary>
    [DataField]
    public float PoorDamageMultiplier = 0.92f;

    /// <summary>Incoming physical and heat damage multiplier for a standard install.</summary>
    [DataField]
    public float StandardDamageMultiplier = 0.86f;

    /// <summary>Incoming physical and heat damage multiplier for a high quality install.</summary>
    [DataField]
    public float HighDamageMultiplier = 0.8f;

    /// <summary>Incoming physical and heat damage multiplier while overclocked.</summary>
    [DataField]
    public float OverclockedDamageMultiplier = 0.72f;

    /// <summary>Bleeding removed per tick for a poor install.</summary>
    [DataField]
    public float PoorClotPerTick = 0.3f;

    /// <summary>Bleeding removed per tick for a standard install.</summary>
    [DataField]
    public float StandardClotPerTick = 0.7f;

    /// <summary>Bleeding removed per tick for a high quality install.</summary>
    [DataField]
    public float HighClotPerTick = 1.2f;

    /// <summary>Bleeding removed per tick while overclocked.</summary>
    [DataField]
    public float OverclockedClotPerTick = 2.4f;
}
