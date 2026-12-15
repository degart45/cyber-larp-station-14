using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Holds a humanoid's installed cyberimplants and its neural load.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CyberwareContainerComponent : Component
{
    public const string ContainerId = "cyberware_implants";

    /// <summary>
    /// Maximum neural load before the body is overloaded.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float MaxNeuralLoad = 100f;

    /// <summary>
    /// Hard limit of the neural interface. Drops to 70 after cyberpsychosis rehabilitation.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float MaxLoadLimit = 100f;

    /// <summary>
    /// Temporary neural load peaks from sandevistan and kerenzikov activations.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public float TemporaryLoad;

    /// <summary>
    /// Time the temporary peaks fade away.
    /// </summary>
    [ViewVariables]
    public TimeSpan TemporaryLoadEnd;

    /// <summary>
    /// Installed implant per body zone.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Dictionary<CyberwareZone, NetEntity> Slots = new();

    /// <summary>
    /// Cached sum of all installed implant loads.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public float CurrentLoad;
}
