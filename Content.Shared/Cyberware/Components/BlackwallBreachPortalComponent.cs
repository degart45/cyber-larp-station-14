using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// The Blackwall breach portal. Spawns allied Blackwall robots and can be destroyed by damage.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class BlackwallBreachPortalComponent : Component
{
    /// <summary>The AI or carrier who opened the portal.</summary>
    [DataField]
    public NetEntity Summoner;

    /// <summary>AI level that opened the portal (1 to 3).</summary>
    [DataField]
    public int Level = 1;

    /// <summary>Hit points of the portal.</summary>
    [DataField]
    public float MaxHp = 60f;

    /// <summary>Second wave: melee robots still to spawn.</summary>
    [DataField]
    public int Wave2Melee;

    /// <summary>Second wave: ranged robots still to spawn.</summary>
    [DataField]
    public int Wave2Ranged;

    /// <summary>True when the second wave ranged robots are elite variants.</summary>
    [DataField]
    public bool Wave2Elite;

    /// <summary>Time of the second wave; TimeSpan.Zero when there is no second wave.</summary>
    [DataField]
    public TimeSpan NextWave;
}
