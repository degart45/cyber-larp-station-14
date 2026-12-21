using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.Server.Stands;

/// <summary>
/// Stores the hull tiles that a space portal removed so they can be restored when the portal closes.
/// </summary>
[RegisterComponent]
public sealed partial class StandSpaceBreachComponent : Component
{
    public List<(EntityUid GridUid, Vector2i Indices, Tile OriginalTile)> RemovedTiles = new();
}
