using System.Collections.Generic;
using Robust.Shared.GameObjects;

namespace Content.Shared.Cyberware.Components;

/// <summary>
/// The 3x3 Zaslon dome. While the AI stays inside, projectiles do not hurt it and it can move
/// through solid walls. When the dome ends or the AI leaves it, the AI is moved out of walls.
/// </summary>
[RegisterComponent]
public sealed partial class BlackwallDomeComponent : Component
{
    /// <summary>The AI that owns this dome.</summary>
    [DataField]
    public EntityUid AiOwner;

    /// <summary>Radius in tiles (half of the 3x3 size).</summary>
    [DataField]
    public float Radius = 1.5f;

    /// <summary>Time when the dome ends.</summary>
    public TimeSpan EndTime;

    /// <summary>AI entities currently protected inside the dome.</summary>
    public HashSet<EntityUid> Inside = new();
}
