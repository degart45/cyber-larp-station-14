using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// The 2x2 Breach Rift opened by Zaslon in its Prime phase. It disables devices around it,
/// stores robot charges and can be destroyed by weapon fire.
/// </summary>
[RegisterComponent]
public sealed partial class BlackwallRiftComponent : Component
{
    /// <summary>The AI that owns this rift.</summary>
    [DataField]
    public EntityUid AiOwner;

    /// <summary>Hit points of the rift.</summary>
    [DataField]
    public float MaxHp = 650f;

    /// <summary>Accumulated robot charges, up to three.</summary>
    [DataField]
    public int BotCharges;

    /// <summary>Time of the next robot charge.</summary>
    [DataField]
    public TimeSpan NextBotCharge;

    /// <summary>Time of the next energy storm pulse.</summary>
    [DataField]
    public TimeSpan NextStorm;

    /// <summary>Radius in tiles where AI abilities are free of RAM cost.</summary>
    [DataField]
    public float BonusRadius = 7f;

    /// <summary>Radius in tiles of the passive energy storm.</summary>
    [DataField]
    public float StormRadius = 7f;
}
