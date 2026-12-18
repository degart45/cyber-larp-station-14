using System.Numerics;
using Content.Server.Station.Events;
using Content.Shared.Doors.Components;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Content.Shared.Station.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Log;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.Cyberware;

/// <summary>
/// After a station or grid is initialized, puts the cyberware dispensers and both ripperdocs
/// next to a medbay anchor. Placement is idempotent and runs in three passes:
/// 1) radius 1..4 around medbay anchors, 2) radius 5..8 around medbay anchors,
/// 3) radius 1..4 around other station anchors.
/// Tiles that are space, walls, doors, windows or other hard solid structures are skipped.
/// </summary>
public sealed partial class CyberwarePlacementSystem : EntitySystem
{
    private static readonly EntProtoId CivilianVendor = "CyberwareVendingCivilian";
    private static readonly EntProtoId MilitaryVendor = "CyberwareVendingMilitary";
    private static readonly EntProtoId Autodoc = "CyberwareAutodoc";
    private static readonly EntProtoId Ripperdoc = "CyberwareRipperdoc";
    private static readonly EntProtoId ReworkStation = "CyberwareReworkStation";

    private static readonly EntProtoId[] Machines =
    {
        CivilianVendor, Autodoc, MilitaryVendor, Ripperdoc, ReworkStation,
    };

    /// <summary>Medbay entities that mark a good place for the cyberware machines.</summary>
    private static readonly HashSet<string> MedicalAnchors = new(StringComparer.OrdinalIgnoreCase)
    {
        "VendingMachineMedical",
        "NanoMedPlus",
        "VendingMachineNanoMed",
        "VendingMachineChem",
        "VendingMachineChemicals",
        "MedicalBed",
        "CloningPod",
    };

    /// <summary>Other station anchors used by the last-resort pass on crowded maps.</summary>
    private static readonly HashSet<string> FallbackAnchors = new(StringComparer.OrdinalIgnoreCase)
    {
        "Protolathe",
        "Autolathe",
        "ResearchServer",
        "ResearchAndDevelopmentServer",
        "VendingMachineSec",
    };

    private static readonly Vector2[] CardinalDirections =
    {
        new(1f, 0f), new(-1f, 0f), new(0f, 1f), new(0f, -1f),
    };

    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ILogManager _logManager = default!;

    private ISawmill _sawmill = default!;

    public override void Initialize()
    {
        base.Initialize();

        _sawmill = _logManager.GetSawmill("cyberware.placement");

        SubscribeLocalEvent<StationPostInitEvent>(OnStationPostInit);
        SubscribeLocalEvent<GridInitializeEvent>(OnGridInit);
    }

    private void OnGridInit(GridInitializeEvent args)
    {
        PlaceOnGridWithLog(args.EntityUid);
    }

    private void OnStationPostInit(ref StationPostInitEvent args)
    {
        var station = args.Station.Owner;
        var placedAny = false;

        var query = EntityQueryEnumerator<StationMemberComponent>();
        while (query.MoveNext(out var grid, out var member))
        {
            if (member.Station != station)
                continue;

            placedAny = true;
            PlaceOnGridWithLog(grid);
        }

        if (!placedAny)
            _sawmill.Info($"No station grid found for station {station}; cyberware machines were not spawned.");
    }

    private void PlaceOnGridWithLog(EntityUid grid)
    {
        if (!TryComp<StationMemberComponent>(grid, out _))
            return;

        var anchors = GetAnchorsOnGrid(grid);
        if (anchors.Count == 0)
        {
            _sawmill.Info($"No medbay anchor found on grid {grid}; cyberware machines were not spawned.");
            return;
        }

        var existing = GetExistingPrototypes(grid);
        var pending = new List<EntProtoId>();
        foreach (var proto in Machines)
        {
            if (!existing.Contains(proto.Id))
                pending.Add(proto);
        }

        if (pending.Count == 0)
            return;

        var medical = new List<EntityUid>();
        var fallback = new List<EntityUid>();
        foreach (var anchor in anchors)
        {
            if (MedicalAnchors.Contains(anchor.PrototypeId))
                medical.Add(anchor.Uid);
            else if (FallbackAnchors.Contains(anchor.PrototypeId))
                fallback.Add(anchor.Uid);
        }

        var usedTiles = new HashSet<Vector2i>();
        var total = new List<string>();

        // Pass 1: radius 1..4 around medbay anchors.
        var pass1 = RunPass(grid, medical, 1, 4, pending, usedTiles);
        total.AddRange(pass1);
        _sawmill.Info($"Pass 1 (medbay anchors, radius 1..4) on grid {grid}: placed {pass1.Count}: {string.Join(", ", pass1)}");

        // Pass 2: radius 5..8 around medbay anchors.
        var pass2 = RunPass(grid, medical, 5, 8, pending, usedTiles);
        total.AddRange(pass2);
        if (pass2.Count > 0 || pending.Count > 0)
            _sawmill.Info($"Pass 2 (medbay anchors, radius 5..8) on grid {grid}: placed {pass2.Count}: {string.Join(", ", pass2)}");

        // Pass 3: radius 1..4 around other station anchors.
        if (pending.Count > 0)
        {
            var pass3 = RunPass(grid, fallback, 1, 4, pending, usedTiles);
            total.AddRange(pass3);
            _sawmill.Info($"Pass 3 (station anchors, radius 1..4) on grid {grid}: placed {pass3.Count}: {string.Join(", ", pass3)}");
        }

        if (total.Count > 0)
            _sawmill.Info($"Placed {total.Count} cyberware machines on grid {grid}: {string.Join(", ", total)}");

        if (pending.Count > 0)
        {
            var missing = new List<string>();
            foreach (var proto in pending)
                missing.Add(proto.Id);

            _sawmill.Info($"Unplaced cyberware machines on grid {grid}: {string.Join(", ", missing)}");
        }
    }

    /// <summary>Places pending machines around the given anchors within a radius ring.</summary>
    private List<string> RunPass(
        EntityUid grid,
        List<EntityUid> anchors,
        int minRadius,
        int maxRadius,
        List<EntProtoId> pending,
        HashSet<Vector2i> usedTiles)
    {
        var placed = new List<string>();
        if (pending.Count == 0 || anchors.Count == 0)
            return placed;

        var offsets = BuildOffsets(minRadius, maxRadius);

        foreach (var anchor in anchors)
        {
            if (pending.Count == 0)
                break;

            if (!TryComp(anchor, out TransformComponent? anchorXform) || anchorXform.GridUid != grid)
                continue;

            foreach (var offset in offsets)
            {
                if (pending.Count == 0)
                    break;

                var coords = anchorXform.Coordinates.Offset(offset);
                if (_transform.GetGrid(coords) != grid)
                    continue;

                var tile = new Vector2i((int) MathF.Floor(coords.Position.X), (int) MathF.Floor(coords.Position.Y));
                if (usedTiles.Contains(tile) || IsBlocked(coords))
                    continue;

                var proto = pending[0];
                pending.RemoveAt(0);

                Spawn(proto, coords);
                usedTiles.Add(tile);
                placed.Add($"{proto.Id}@({coords.Position.X:0.0},{coords.Position.Y:0.0})");
            }
        }

        return placed;
    }

    private static List<Vector2> BuildOffsets(int minRadius, int maxRadius)
    {
        var offsets = new List<Vector2>();
        for (var dx = -maxRadius; dx <= maxRadius; dx++)
        {
            for (var dy = -maxRadius; dy <= maxRadius; dy++)
            {
                if (dx == 0 && dy == 0)
                    continue;

                var chebyshev = Math.Max(Math.Abs(dx), Math.Abs(dy));
                if (chebyshev < minRadius || chebyshev > maxRadius)
                    continue;

                offsets.Add(new Vector2(dx, dy));
            }
        }

        offsets.Sort((a, b) =>
        {
            var cmp = a.LengthSquared().CompareTo(b.LengthSquared());
            if (cmp != 0)
                return cmp;

            cmp = a.X.CompareTo(b.X);
            return cmp != 0 ? cmp : a.Y.CompareTo(b.Y);
        });

        return offsets;
    }

    private List<(EntityUid Uid, string PrototypeId)> GetAnchorsOnGrid(EntityUid grid)
    {
        var anchors = new List<(EntityUid, string)>();

        var query = EntityQueryEnumerator<MetaDataComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var meta, out var xform))
        {
            if (xform.GridUid != grid)
                continue;

            if (meta.EntityPrototype == null)
                continue;

            var id = meta.EntityPrototype.ID;
            if (!MedicalAnchors.Contains(id) && !FallbackAnchors.Contains(id))
                continue;

            anchors.Add((uid, id));
        }

        return anchors;
    }

    private HashSet<string> GetExistingPrototypes(EntityUid grid)
    {
        var result = new HashSet<string>();

        var query = EntityQueryEnumerator<MetaDataComponent, TransformComponent>();
        while (query.MoveNext(out _, out var meta, out var xform))
        {
            if (xform.GridUid != grid)
                continue;

            if (meta.EntityPrototype != null)
                result.Add(meta.EntityPrototype.ID);
        }

        return result;
    }

    private bool IsBlocked(EntityCoordinates coords)
    {
        if (IsTileObstructed(coords, out _))
            return true;

        // Do not block the tile straight in front of a door on a narrow passage.
        var hasAdjacentDoor = false;
        var freeNeighbors = 0;

        foreach (var direction in CardinalDirections)
        {
            if (IsTileObstructed(coords.Offset(direction), out var neighborHasDoor))
            {
                if (neighborHasDoor)
                    hasAdjacentDoor = true;

                continue;
            }

            freeNeighbors++;
        }

        return hasAdjacentDoor && freeNeighbors < 2;
    }

    /// <summary>
    /// Checks whether a tile is space, empty, a door or blocked by a hard collider.
    /// Cables, pipes, decals, lamps and subfloor tiles do not block.
    /// </summary>
    private bool IsTileObstructed(EntityCoordinates coords, out bool hasDoor)
    {
        hasDoor = false;

        if (!_turf.TryGetTileRef(coords, out var tileRef)
            || tileRef.Value.Tile.IsEmpty
            || _turf.IsSpace(tileRef.Value))
        {
            return true;
        }

        var entities = new HashSet<EntityUid>();
        _lookup.GetEntitiesInRange(coords, 0.45f, entities);

        var blocked = false;
        foreach (var uid in entities)
        {
            if (HasComp<DoorComponent>(uid))
            {
                hasDoor = true;
                blocked = true;
                continue;
            }

            if (TryComp<PhysicsComponent>(uid, out var physics) && physics.Hard && physics.CanCollide)
                blocked = true;
        }

        return blocked;
    }
}
