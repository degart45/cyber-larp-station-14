using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Marks an item as a cyberimplant.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CyberImplantComponent : Component
{
    [DataField(required: true), AutoNetworkedField]
    public CyberwareZone SlotZone;

    [DataField, AutoNetworkedField]
    public CyberwareTier Tier = CyberwareTier.Civilian;

    /// <summary>
    /// Neural load in percent before the quality modifier.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float BaseNeuralLoad = 10f;

    [DataField, AutoNetworkedField]
    public CyberwareQuality Quality = CyberwareQuality.Standard;
}
