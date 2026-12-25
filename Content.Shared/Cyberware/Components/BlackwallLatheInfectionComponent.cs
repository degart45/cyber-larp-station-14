using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Temporary Blackwall infection of a lathe. The lathe sparks for ten seconds and then
/// spawns a mini-bot unless a cyberdeck remote hack cancels it first.
/// </summary>
[RegisterComponent]
public sealed partial class BlackwallLatheInfectionComponent : Component
{
    /// <summary>The AI that infected the lathe.</summary>
    [DataField]
    public EntityUid Ai;

    /// <summary>Time when the mini-bot spawns.</summary>
    [DataField]
    public TimeSpan EndTime;

    /// <summary>Time of the next spark effect and sound.</summary>
    [DataField]
    public TimeSpan NextSpark;
}
