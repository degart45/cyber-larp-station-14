using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Temporary full control over a host body by the viral AI. The AI player walks the body,
/// the body burns with heat, and the victim is put into an observer ghost until it ends.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class BlackwallTakeoverComponent : Component
{
    /// <summary>The AI entity parked in the network while the mind is in the body.</summary>
    [DataField, AutoNetworkedField]
    public NetEntity AiEntity;

    /// <summary>Mind of the AI player.</summary>
    [DataField]
    public EntityUid AiMind;

    /// <summary>Mind of the victim.</summary>
    [DataField]
    public EntityUid VictimMind;

    /// <summary>Pinned observer entity of the victim while the body is controlled.</summary>
    [DataField]
    public EntityUid VictimGhost;

    /// <summary>Time when control ends.</summary>
    [DataField]
    public TimeSpan EndTime;

    /// <summary>Next heat tick time.</summary>
    [DataField]
    public TimeSpan NextHeat;

    /// <summary>Heat damage per second applied to the controlled body.</summary>
    [DataField]
    public float HeatDamage = 1.5f;
}
