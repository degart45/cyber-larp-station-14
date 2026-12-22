namespace Content.Server.Stands;

/// <summary>
/// Marks a stand gravity anomaly. While it pulls a living target in range,
/// it periodically emits a shockwave that pushes everything away from itself.
/// </summary>
[RegisterComponent]
public sealed partial class StandGravityAnomalyComponent : Component
{
    [DataField]
    public float LivingCheckRange = 8f;

    [DataField]
    public float PushRange = 8f;

    [DataField]
    public float PushStrength = 10f;

    [DataField]
    public float PushInterval = 3f;

    public TimeSpan NextPushTime;
}
