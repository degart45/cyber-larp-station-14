using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Sandevistan combat implant: a military grade spine chip that speeds the owner up and
/// slows the world around them. Every faction variant is the same code with different fields.
/// </summary>
[RegisterComponent]
public sealed partial class CyberImplantSandevistanComponent : Component
{
    /// <summary>Radius of the time dilation field in tiles.</summary>
    [DataField]
    public float Radius = 10f;

    /// <summary>Live extraction tears the spine apart, so it is only allowed on a corpse.</summary>
    [DataField]
    public bool CannotExtractAlive = true;

    /// <summary>Owner movement speed modifier while the implant runs.</summary>
    [DataField]
    public float OwnerSpeedMultiplier = 1.4f;

    /// <summary>Owner melee attack rate modifier while the implant runs (shorter attack delay).</summary>
    [DataField]
    public float OwnerAttackRateMultiplier = 1.5f;

    /// <summary>How many times slower other living things move inside the field. 3.5 means x0.29 speed.</summary>
    [DataField]
    public float DomeSlowMultiplier = 3.5f;

    /// <summary>How many times longer melee attacks take for everyone else inside the field.</summary>
    [DataField]
    public float DomeAttackSlowMultiplier = 1.5f;

    /// <summary>How many times slower projectiles fly inside the field. 4 means x0.25 speed.</summary>
    [DataField]
    public float BulletSlowMultiplier = 4f;

    /// <summary>Seconds of run time on a standard quality install.</summary>
    [DataField]
    public float Duration = 4.5f;

    /// <summary>Seconds of cooldown on a standard quality install.</summary>
    [DataField]
    public float Cooldown = 40f;

    /// <summary>Duration scale for a poor install.</summary>
    [DataField]
    public float PoorDurationMultiplier = 0.78f;

    [DataField]
    public float HighDurationMultiplier = 1.22f;

    [DataField]
    public float OverclockedDurationMultiplier = 1.56f;

    /// <summary>Cooldown scale for a poor install.</summary>
    [DataField]
    public float PoorCooldownMultiplier = 1.05f;

    [DataField]
    public float HighCooldownMultiplier = 0.95f;

    [DataField]
    public float OverclockedCooldownMultiplier = 0.88f;

    /// <summary>A poor install burns the nervous system out when the run ends.</summary>
    [DataField]
    public float PoorBacklashDamage = 10f;

    /// <summary>Damage applied to the owner when a normal run ends. Blocked by neuropozyne.</summary>
    [DataField]
    public DamageSpecifier? DamageOnEnd;

    /// <summary>Neural load ratio that counts as cyberpsychosis and unlocks the overclocked timings.</summary>
    [DataField]
    public float OverclockedLoadRatio = 0.8f;

    /// <summary>Damage dealt to the corpse when the chip is pulled out.</summary>
    [DataField]
    public float ExtractBruteDamage = 30f;

    /// <summary>Cellular damage dealt to the corpse when the chip is pulled out.</summary>
    [DataField]
    public float ExtractCellularDamage = 30f;

    /// <summary>Afterimage palette from the body to the end of the trail.</summary>
    [DataField]
    public List<Color> TrailPalette = new()
    {
        Color.FromHex("#00FF9D"),
        Color.FromHex("#00B8FF"),
    };

    /// <summary>Afterimage palette used during cyberpsychosis.</summary>
    [DataField]
    public List<Color> OverclockedTrailPalette = new()
    {
        Color.FromHex("#A50A0A"),
        Color.FromHex("#E0180A"),
        Color.FromHex("#FF5A0A"),
        Color.FromHex("#FF9A12"),
    };

    [DataField]
    public SoundSpecifier OnSound = new SoundPathSpecifier("/Audio/Weapons/ebladeon.ogg");

    [DataField]
    public SoundSpecifier OffSound = new SoundPathSpecifier("/Audio/Weapons/ebladeoff.ogg");
}
