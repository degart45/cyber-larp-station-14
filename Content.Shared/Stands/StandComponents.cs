using Robust.Shared.GameStates;

namespace Content.Shared.Stands;

public enum StandKind : byte
{
    RobustPower,
    FalledFromHeaven,
    PatchToHeaven,
    Holoparasite,
    HoloparasiteAwakened,
    RobustPowerRequiem,
    Assassin,
    AssassinRequiem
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

    // Effects saved when the stand is recalled and restored on the next summon.
    [DataField]
    public bool HasSavedEffects;

    [DataField]
    public bool SavedFlying;

    [DataField]
    public bool SavedSpaceMove;

    [DataField]
    public bool SavedMagboots;

    [DataField]
    public EntityUid? SavedTarget;

    [DataField]
    public EntityUid? SavedFirstPortal;

    [DataField]
    public EntityUid? SavedSecondPortal;

    [DataField]
    public EntityUid? SavedSpacePortal;

    [DataField]
    public EntityUid? SavedSpaceExitPortal;

    [DataField]
    public EntityUid? SavedGravityAnomaly;

    [DataField]
    public EntityUid? SavedZeroGTarget;

    [DataField]
    public TimeSpan SavedZeroGEnd;

    /// <summary>
    /// The player appointed by the Assassin requiem to control the stand until revoked.
    /// </summary>
    public EntityUid? AssassinAuthorized;
}

/// <summary>
/// Placed on a player appointed by the Assassin requiem. Grants access to the stand actions.
/// </summary>
[RegisterComponent]
public sealed partial class StandAppointedOwnerComponent : Component
{
    [DataField]
    public EntityUid Master;
}

[RegisterComponent]
public sealed partial class DignityComponent : Component
{
}

[RegisterComponent]
public sealed partial class StandDrinkProgressComponent : Component
{
    /// <summary>
    /// Total amount of JuiceThatMakesYouWeh drunk over this body's lifetime.
    /// </summary>
    [DataField]
    public float WehJuiceConsumed;

    /// <summary>
    /// The 50 unit reward was already given.
    /// </summary>
    [DataField]
    public bool RewardGranted;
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

    /// <summary>
    /// The distance leash is ignored until this time (used after the acoustic jump).
    /// </summary>
    [DataField]
    public TimeSpan LeashEnd;

    /// <summary>
    /// The entity the stand guards. Null when the stand is not blocking.
    /// </summary>
    [DataField]
    public EntityUid? BlockTarget;

    /// <summary>
    /// Health of the guard barrier while blocking. The stand cannot act when it reaches zero.
    /// </summary>
    [DataField]
    public float BlockHealth = 150f;

    public float CurrentBlockHealth;

    /// <summary>
    /// The guard barrier is broken: the stand cannot use actions, chase or attack until it is recalled.
    /// </summary>
    public bool Exhausted;

    /// <summary>
    /// The current target was chosen by the stand AI, not by the owner.
    /// </summary>
    public bool AiTarget;

    /// <summary>
    /// The current guard was raised by the stand AI, not by the owner.
    /// </summary>
    public bool AiAutoGuard;

    /// <summary>
    /// Time when the automatic guard is lowered.
    /// </summary>
    public TimeSpan AiGuardUntil;

    /// <summary>
    /// Next time the stand AI scans for nearby hostile mobs.
    /// </summary>
    public TimeSpan AiNextScan;
}

/// <summary>
/// Marks the owner and the sound stand while the sound stand is active.
/// The client overlay uses it to draw moving entities through walls.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class StandEchoLocationComponent : Component
{
    public const float DefaultRange = 8f;
}

/// <summary>
/// Placed on a horn so it can awaken the sound stand.
/// </summary>
[RegisterComponent]
public sealed partial class StandAwakeningHonkerComponent : Component;

/// <summary>
/// Placed on the stand upgrade arrow item.
/// </summary>
[RegisterComponent]
public sealed partial class StandUpgradeArrowComponent : Component;

/// <summary>
/// Played on a stand portal so it shows the opening animation once and then loops.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class StandPortalOpeningComponent : Component
{
    [DataField, AutoNetworkedField]
    public TimeSpan EndTime;

    [DataField, AutoNetworkedField]
    public string LoopState = "portal";
}
