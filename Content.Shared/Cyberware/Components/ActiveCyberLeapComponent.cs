using System.Numerics;
using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;
using Robust.Shared.Physics.Components;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Marker for a body in the middle of a cyber leap. The shared system ends the leap when the
/// body travelled far enough, hit a wall or ran out of time.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ActiveCyberLeapComponent : Component
{
    /// <summary>World position where the leap started.</summary>
    [AutoNetworkedField]
    public Vector2 StartPosition;

    /// <summary>World position seen on the last tick. Local, because each side updates it.</summary>
    public Vector2 LastPosition;

    /// <summary>Distance in world units the body must cover.</summary>
    [AutoNetworkedField]
    public float TargetDistance;

    /// <summary>Movement per tick below this value counts as a wall.</summary>
    [AutoNetworkedField]
    public float StuckEpsilon = 0.01f;

    /// <summary>Time the leap started.</summary>
    [AutoNetworkedField]
    public TimeSpan StartTime;

    /// <summary>Hard deadline of the leap.</summary>
    [AutoNetworkedField]
    public TimeSpan EndTime;

    /// <summary>Collision mask the body has during the leap.</summary>
    [AutoNetworkedField]
    public int FlightMask;

    /// <summary>Collision mask the body had before the leap. Restored on <c>EndLeap</c>.</summary>
    [AutoNetworkedField]
    public int OriginalMask;

    /// <summary>Collision layer the body had before the leap. Restored on <c>EndLeap</c>.</summary>
    [AutoNetworkedField]
    public int OriginalLayer;

    /// <summary>Body status before the leap. Restored on <c>EndLeap</c>.</summary>
    [AutoNetworkedField]
    public BodyStatus OriginalBodyStatus = BodyStatus.OnGround;

    /// <summary>Local flag: last position was initialized after the component arrived.</summary>
    public new bool Initialized;

    /// <summary>Local flag: the flight mask is already applied.</summary>
    public bool MaskApplied;
}
