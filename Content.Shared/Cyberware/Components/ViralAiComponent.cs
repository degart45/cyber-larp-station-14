using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// The viral AI "Zaslon". It stores the AI level, RAM and stability, and is carried by the
/// immaterial AI entity or by the body of an incarnated carrier.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ViralAiComponent : Component
{
    /// <summary>AI power level, 1 to 3.</summary>
    [DataField, AutoNetworkedField]
    public int Level = 1;

    /// <summary>Current stability of the AI.</summary>
    [DataField, AutoNetworkedField]
    public float Stability = 100f;

    /// <summary>Maximum stability of the AI.</summary>
    [DataField]
    public float MaxStability = 100f;

    /// <summary>Current RAM of the AI.</summary>
    [DataField, AutoNetworkedField]
    public float Ram;

    /// <summary>Maximum RAM of the AI.</summary>
    [DataField, AutoNetworkedField]
    public float MaxRam = 100f;

    /// <summary>Passive RAM generation, in RAM per second.</summary>
    [DataField]
    public float PassiveRegen = 2f;

    /// <summary>
    /// True while the AI lives inside an incarnated carrier body. The cyberdeck overlay must
    /// not draw a second silhouette on top of the body in this state.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool CarrierHost;

    /// <summary>
    /// Structural hits taken by the network form. Five hits destroy the network form.
    /// Hidden and reset inside a carrier body.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int StructuralHits;

    /// <summary>Remaining incarnation charges. The AI starts with one charge.</summary>
    [DataField]
    public int IncarnateCharges = 1;

    /// <summary>Posthumous final incarnation charge granted when the Prime rift collapses.</summary>
    [DataField, AutoNetworkedField]
    public bool FinalCharge;

    /// <summary>True while the rift keeps the AI in its Prime form.</summary>
    [DataField, AutoNetworkedField]
    public bool PrimeActive;

    /// <summary>Permanent physical damage taken by the AI in its vulnerable/Prime form.</summary>
    [DataField]
    public float PermanentDamage;

    /// <summary>True after the one-time Breach Rift was opened this round.</summary>
    [DataField]
    public bool RiftUsed;

    /// <summary>Extra lathe hack cooldown, +6 seconds per successful infection.</summary>
    [DataField]
    public float LatheCooldownBonus;
}
