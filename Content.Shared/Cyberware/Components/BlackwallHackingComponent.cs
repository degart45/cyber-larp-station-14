using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Active hacking channel of Zaslon on a server, console, telecom server or APC.
/// While it lasts the AI gets RAM and is vulnerable to normal damage.
/// </summary>
[RegisterComponent]
public sealed partial class BlackwallHackingComponent : Component
{
    /// <summary>Entity being hacked.</summary>
    [DataField]
    public EntityUid Target;

    /// <summary>Next one-second tick of the hack.</summary>
    [DataField]
    public TimeSpan NextTick;
}
