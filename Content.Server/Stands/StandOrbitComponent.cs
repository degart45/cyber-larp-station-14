using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.Server.Stands;

/// <summary>
/// Active gravity vortex of the robust power requiem.
/// Orbits nearby entities, stores lifted floor tiles and restores them at the end.
/// </summary>
[RegisterComponent]
public sealed partial class StandOrbitComponent : Component
{
    public TimeSpan EndTime;

    [DataField]
    public float Radius = 6f;

    [DataField]
    public float FloorRadius = 3f;

    [DataField]
    public float AngularSpeed = 1.6f;

    [DataField]
    public float ImpulseForce = 14f;

    public List<(EntityUid GridUid, Vector2i Indices, Tile OriginalTile)> RemovedTiles = new();
}
