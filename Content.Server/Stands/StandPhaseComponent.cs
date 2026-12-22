using System.Collections.Generic;
using System.Numerics;
using Robust.Shared.Map;

namespace Content.Server.Stands;

/// <summary>
/// Tracks the changed collision masks of the owner while the phase resonance is active.
/// </summary>
[RegisterComponent]
public sealed partial class StandPhaseComponent : Component
{
    public Dictionary<string, int> OriginalMasks = new();
    public Vector2 LastSafePosition;
    public MapId MapId;
}
