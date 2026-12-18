using Robust.Shared.GameStates;

namespace Content.Shared.Stands;

public enum StandKind : byte
{
    RobustPower,
    FalledFromHeaven,
    PatchToHeaven
}

/// <summary>
/// Placed on the owner of a stand. Keeps the current stand and its state.
/// </summary>
[RegisterComponent]
public sealed partial class StandOwnerComponent : Component
{
    [DataField]
    public StandKind Kind = StandKind.RobustPower;

    [DataField]
    public EntityUid? Stand;

    /// <summary>
    /// The owner used the patch injector, so the stand can awaken into its god form.
    /// </summary>
    [DataField]
    public bool Awakened;

    /// <summary>
    /// The owner died while controlling the stand. The stand is lost forever.
    /// </summary>
    [DataField]
    public bool ForeverLost;
}

[RegisterComponent]
public sealed partial class StandInjectorComponent : Component
{
    [DataField]
    public StandKind Kind = StandKind.RobustPower;

    /// <summary>
    /// Awakens the Falled from heaven stand into The patch to heaven.
    /// </summary>
    [DataField]
    public bool IsPatchInjector;
}

[RegisterComponent]
public sealed partial class StandComponent : Component
{
    [DataField]
    public EntityUid Master;

    [DataField]
    public StandKind Kind = StandKind.RobustPower;

    /// <summary>
    /// Maximum distance from the master. 0 means no limit.
    /// </summary>
    [DataField]
    public float MaxRange = 10f;

    /// <summary>
    /// Distance at which the stand loses its current target.
    /// </summary>
    [DataField]
    public float ViewRange = 14f;

    [DataField]
    public EntityUid? Target;

    [DataField]
    public bool Controlled;

    [DataField]
    public EntityUid? ControllerMind;

    [DataField]
    public float MoveSpeed = 5f;

    [DataField]
    public float MeleeDamage = 10f;

    [DataField]
    public string MeleeDamageType = "Blunt";

    [DataField]
    public float MeleeCooldown = 1f;

    /// <summary>
    /// Distance at which the stand can hit its target.
    /// </summary>
    [DataField]
    public float AttackRange = 1.2f;

    [DataField]
    public TimeSpan NextAttackTime;

    [DataField]
    public bool Flying;

    [DataField]
    public bool SpaceMove;

    [DataField]
    public bool Magboots;

    [DataField]
    public EntityUid? ZeroGTarget;

    [DataField]
    public TimeSpan ZeroGEnd;

    [DataField]
    public EntityUid? FirstPortal;

    [DataField]
    public EntityUid? SecondPortal;

    [DataField]
    public EntityUid? SpacePortal;

    [DataField]
    public EntityUid? SpaceExitPortal;

    [DataField]
    public EntityUid? GravityAnomaly;

    [DataField]
    public bool Transferring;
}
