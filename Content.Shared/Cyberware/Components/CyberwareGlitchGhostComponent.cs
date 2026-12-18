using System.Numerics;
using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Networked marker for an overload hallucination: a duplicate silhouette or a second eye.
/// The server moves it with the body and deletes it by time; every client draws the copy.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CyberwareGlitchGhostComponent : Component
{
    /// <summary>The body whose sprite is copied.</summary>
    [DataField, AutoNetworkedField]
    public NetEntity Source;

    /// <summary>True = show only the Eyes layer, false = copy the whole body.</summary>
    [DataField, AutoNetworkedField]
    public bool EyeOnly;

    /// <summary>Sprite alpha at birth; it fades to zero over <see cref="Life"/>.</summary>
    [DataField, AutoNetworkedField]
    public float Alpha = 0.25f;

    /// <summary>Total lifetime in seconds.</summary>
    [DataField, AutoNetworkedField]
    public float Life = 0.8f;

    /// <summary>Random phase of the sway.</summary>
    [DataField, AutoNetworkedField]
    public float Phase;

    /// <summary>Sway amplitude in tiles. Zero means no sway.</summary>
    [DataField, AutoNetworkedField]
    public Vector2 SwayAmplitude;
}
