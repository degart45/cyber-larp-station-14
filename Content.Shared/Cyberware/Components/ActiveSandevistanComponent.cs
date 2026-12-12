using Content.Shared.Damage;
using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;
using Robust.Shared.Maths;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Present on a body while its sandevistan runs. Drives the time dilation field, the reflex
/// boost and the client afterimages.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ActiveSandevistanComponent : Component
{
    /// <summary>Cyberpsychosis run: longer duration, faster reload and an aggressive visual palette.</summary>
    [DataField, AutoNetworkedField]
    public bool Overclocked;

    [DataField, AutoNetworkedField]
    public CyberwareQuality Quality = CyberwareQuality.Standard;

    /// <summary>Radius of the field in tiles.</summary>
    [DataField, AutoNetworkedField]
    public float Radius = 10f;

    [DataField, AutoNetworkedField]
    public float SpeedMultiplier = 1.4f;

    [DataField]
    public float AttackRateMultiplier = 1.5f;

    [DataField]
    public float TargetSpeedMultiplier = 0.28f;

    [DataField]
    public float TargetAttackRateMultiplier = 0.66f;

    [DataField, AutoNetworkedField]
    public float ProjectileSpeedMultiplier = 0.25f;

    /// <summary>Damage applied to the owner when the run ends (poor installs and faction side effects).</summary>
    [DataField]
    public DamageSpecifier? EndDamage;

    /// <summary>Afterimage palette of the implant that started this run.</summary>
    [DataField, AutoNetworkedField]
    public List<Color> TrailPalette = new();

    /// <summary>Afterimage palette used during cyberpsychosis.</summary>
    [DataField, AutoNetworkedField]
    public List<Color> OverclockedTrailPalette = new();

    /// <summary>When the run ends. Networked so clients can stop slowing bullets on time.</summary>
    [DataField, AutoNetworkedField]
    public TimeSpan EndTime;
}
