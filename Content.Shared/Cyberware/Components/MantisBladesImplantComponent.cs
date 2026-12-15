using Robust.Shared.Audio;
using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Mantis blades: a military arm implant that extends a blade out of each hand.
/// Only the server reads and writes these fields.
/// </summary>
[RegisterComponent]
public sealed partial class MantisBladesImplantComponent : Component
{
    /// <summary>True while the blades are out of the forearms.</summary>
    [ViewVariables]
    public bool Active;

    /// <summary>Body that owns the implant. Valid while <see cref="Active"/> is true.</summary>
    [ViewVariables]
    public EntityUid Body;

    /// <summary>Blades spawned into the hands of the owner.</summary>
    [ViewVariables]
    public List<EntityUid> SpawnedBlades = new();

    /// <summary>Action cooldown in seconds for a poor or standard install.</summary>
    [DataField]
    public float BaseUseDelay = 4f;

    /// <summary>Action cooldown in seconds for a high quality install.</summary>
    [DataField]
    public float HighUseDelay = 2.5f;

    /// <summary>Action cooldown in seconds during cyberpsychosis.</summary>
    [DataField]
    public float OverclockedUseDelay = 1f;

    /// <summary>Neural load ratio that counts as cyberpsychosis and unlocks the overclocked stats.</summary>
    [DataField]
    public float OverclockedLoadRatio = 0.8f;

    /// <summary>Chance that a poor install cuts its owner on activation.</summary>
    [DataField]
    public float PoorMisfireChance = 0.15f;

    /// <summary>Slash damage a poor install deals to its owner on a misfire.</summary>
    [DataField]
    public float PoorMisfireDamage = 1f;

    /// <summary>Physical damage healed per hit on a living target while overclocked.</summary>
    [DataField]
    public float OverclockedHealPerHit = 2f;

    [DataField]
    public SoundSpecifier DeploySound = new SoundPathSpecifier("/Audio/Weapons/utilityknifeopen.ogg");

    [DataField]
    public SoundSpecifier RetractSound = new SoundPathSpecifier("/Audio/Weapons/utilityknifeclose.ogg");
}
