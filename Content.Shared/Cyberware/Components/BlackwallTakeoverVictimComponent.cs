using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Observer entity of a player whose body is controlled by Zaslon. It is pinned to the body
/// and can only speak while the takeover lasts.
/// </summary>
[RegisterComponent]
public sealed partial class BlackwallTakeoverVictimComponent : Component
{
    /// <summary>The controlled body the victim stays with.</summary>
    [DataField]
    public EntityUid Body;
}
