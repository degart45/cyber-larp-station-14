using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Bright exposure mark left on the viral AI by the trace script: the runner sees the AI
/// from a longer range and through walls while it lasts.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ViralAiExposureComponent : Component
{
    /// <summary>Time when the exposure ends.</summary>
    [DataField, AutoNetworkedField]
    public TimeSpan EndTime;

    /// <summary>The runner who traced the AI.</summary>
    [DataField, AutoNetworkedField]
    public NetEntity Tracker;

    /// <summary>Reveal range for the tracker in tiles.</summary>
    [DataField, AutoNetworkedField]
    public float RevealRange = 18f;
}
