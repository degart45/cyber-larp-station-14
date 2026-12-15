using System.Numerics;
using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// State of a monowire whip strike. The client draws the wind-up string and the orange arc from it.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ActiveMonowireWhipComponent : Component
{
    /// <summary>World position of the strike point.</summary>
    [AutoNetworkedField]
    public Vector2 Target;

    /// <summary>Time the wind-up starts.</summary>
    [AutoNetworkedField]
    public TimeSpan StartTime;

    /// <summary>Time the strike lands.</summary>
    [AutoNetworkedField]
    public TimeSpan StrikeTime;

    /// <summary>Time the strike flash ends.</summary>
    [AutoNetworkedField]
    public TimeSpan EndTime;

    /// <summary>Radius of the strike flash in tiles.</summary>
    [AutoNetworkedField]
    public float Radius = 1f;
}
