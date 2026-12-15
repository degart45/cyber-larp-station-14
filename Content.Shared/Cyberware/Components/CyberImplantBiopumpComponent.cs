using Content.Shared.Chemistry.Components;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// Biopump: a civilian circulatory implant with isolated drug capsules. Each capsule holds a
/// small dose, so an overload of the pump can never empty the whole supply at once.
/// Only the server reads and writes the capsule contents.
/// </summary>
[RegisterComponent]
public sealed partial class CyberImplantBiopumpComponent : Component
{
    /// <summary>Volume of one capsule in units.</summary>
    [DataField]
    public FixedPoint2 CapsuleVolume = 10;

    [DataField]
    public int PoorCapsules = 1;

    [DataField]
    public int StandardCapsules = 2;

    [DataField]
    public int HighCapsules = 3;

    /// <summary>Total damage that triggers an automatic injection.</summary>
    [DataField]
    public float AutoInjectThreshold = 70f;

    /// <summary>Cooldown between two automatic injections.</summary>
    [DataField]
    public float Cooldown = 15f;

    [DataField]
    public SoundSpecifier InjectSound = new SoundPathSpecifier("/Audio/Items/hypospray.ogg");

    /// <summary>Capsule contents. Server side only.</summary>
    public List<Solution> Capsules = new();

    /// <summary>Next time the pump may inject on its own.</summary>
    public TimeSpan NextInject;
}
