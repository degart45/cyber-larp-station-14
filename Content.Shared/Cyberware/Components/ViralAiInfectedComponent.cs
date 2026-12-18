using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Marks a device or carrier infected by the viral AI while the infection lasts. Points at
/// the AI entity so the cyberdeck trace script can find the AI through its host.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ViralAiInfectedComponent : Component
{
    /// <summary>The viral AI that infected this entity.</summary>
    [DataField, AutoNetworkedField]
    public NetEntity Ai;

    /// <summary>Time when the temporary infection ends.</summary>
    [DataField, AutoNetworkedField]
    public TimeSpan EndTime;
}
