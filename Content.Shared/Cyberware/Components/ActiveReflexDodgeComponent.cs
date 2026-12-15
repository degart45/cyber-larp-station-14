using System.Numerics;
using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Marker on a body in the middle of a reflex side-step. Networked, so the client can draw the
/// blue afterimages and stop the body at the same point as the server.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ActiveReflexDodgeComponent : Component
{
    /// <summary>Side of the dash in world space.</summary>
    [AutoNetworkedField]
    public Vector2 Direction;

    /// <summary>Dash velocity in tiles per second.</summary>
    [AutoNetworkedField]
    public float Speed;

    /// <summary>Distance of the dash in tiles.</summary>
    [AutoNetworkedField]
    public float Distance;

    /// <summary>Time the dash started.</summary>
    [AutoNetworkedField]
    public TimeSpan StartTime;

    /// <summary>Time the physical movement stops.</summary>
    [AutoNetworkedField]
    public TimeSpan DashEndTime;

    /// <summary>Time the projectile and melee immunity ends.</summary>
    [AutoNetworkedField]
    public TimeSpan IframeEnd;

    /// <summary>Local flag: the movement velocity was already stopped.</summary>
    public bool DashEnded;

    /// <summary>Number of afterimages to draw.</summary>
    [DataField, AutoNetworkedField]
    public int GhostCount = 5;

    /// <summary>The dodge action whose cooldown is shortened on a successful evade. Server side only.</summary>
    public EntityUid Action;

    /// <summary>Local flag: the evade reward was already given for this dodge.</summary>
    public bool Rewarded;
}
