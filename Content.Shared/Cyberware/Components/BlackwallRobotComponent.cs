using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

public enum BlackwallRobotKind : byte
{
    Melee,
    Ranged,
    Elite,
    Mini,
}

/// <summary>
/// Marks a Blackwall breach robot. Robots of the same faction never hurt each other.
/// </summary>
[RegisterComponent]
public sealed partial class BlackwallRobotComponent : Component
{
    /// <summary>Robot kind for separate live limits and portal respawns.</summary>
    [DataField]
    public BlackwallRobotKind Kind = BlackwallRobotKind.Melee;

    /// <summary>The breach portal that spawned this robot, if any.</summary>
    [ViewVariables]
    public EntityUid? Portal;

    /// <summary>Next allowed point-blank stamina strike for ranged robots.</summary>
    [ViewVariables]
    public TimeSpan NextMelee;

    /// <summary>The AI that owns this robot, used for the mini-bot limit.</summary>
    [ViewVariables]
    public EntityUid Master;
}
