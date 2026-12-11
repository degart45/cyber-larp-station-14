using Robust.Shared.Audio;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Acoustic klaxon: a civilian implant that honks and knocks everyone nearby down.
/// Only the server reads these fields.
/// </summary>
[RegisterComponent]
public sealed partial class CyberImplantHornComponent : Component
{
    /// <summary>Radius in tiles.</summary>
    [DataField]
    public float Range = 3f;

    /// <summary>Action cooldown in seconds before the quality modifier.</summary>
    [DataField]
    public float BaseCooldown = 35f;

    /// <summary>Poor install: enemies fall for this long.</summary>
    [DataField]
    public float PoorOtherKnockdown = 1.5f;

    /// <summary>Poor install: the owner also falls, and for longer.</summary>
    [DataField]
    public float PoorSelfKnockdown = 2.5f;

    /// <summary>Standard install: everyone falls for this long.</summary>
    [DataField]
    public float StandardKnockdown = 2f;

    /// <summary>High install: enemies fall for this long, the owner stays on their feet.</summary>
    [DataField]
    public float HighOtherKnockdown = 2.5f;

    /// <summary>Expanding sound wave played on activation.</summary>
    [DataField]
    public EntProtoId Effect = "EffectCyberwareHornWave";

    /// <summary>Same sound family as the bike horn item.</summary>
    [DataField]
    public SoundSpecifier Sound = new SoundCollectionSpecifier("BikeHorn", AudioParams.Default.WithVariation(0.125f));
}
