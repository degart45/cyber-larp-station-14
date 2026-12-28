using System.Linq;
using System.Numerics;
using Content.Server.Mind;
using Content.Shared.Alert;
using Content.Shared.Atmos.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Ghost.Components;
using Content.Shared.Gravity;
using Content.Shared.Item;
using Content.Shared.Maps;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Prototypes;
using Content.Shared.Nutrition.Components;
using Content.Shared.Popups;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.Slippery;
using Content.Shared.Stands;
using Content.Shared.Temperature.Components;
using Content.Shared.Wall;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Stands;

/// <summary>
/// Heart of the Swarm resource management and total transmutation:
/// items, floor tiles and walls turn into one of 8 swarm castes.
/// </summary>
public sealed partial class SwarmTransmutationSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedMapSystem _mapSystem = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private ITileDefinitionManager _tileDefs = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SwarmMinionSystem _minions = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedGravitySystem _gravity = default!;

    private static readonly ProtoId<RadioChannelPrototype> HiveChannel = "XenoHive";
    private static readonly ProtoId<NpcFactionPrototype> XenoFaction = "Xeno";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HeartOfTheSwarmComponent, ComponentStartup>(OnHeartStartup);
        SubscribeLocalEvent<HeartOfTheSwarmComponent, SwarmAwakenEvent>(OnAwaken);
        SubscribeLocalEvent<HeartOfTheSwarmComponent, SwarmAbsorbEvent>(OnAbsorb);
        SubscribeLocalEvent<HeartOfTheSwarmComponent, MobStateChangedEvent>(OnHeartStateChanged);
    }

    private void OnHeartStartup(EntityUid uid, HeartOfTheSwarmComponent comp, ComponentStartup args)
    {
        var gravity = EnsureComp<MovementIgnoreGravityComponent>(uid);
        gravity.Weightless = true;
        Dirty(uid, gravity);
        EnsureComp<CanMoveInAirComponent>(uid);
        EnsureComp<NoSlipComponent>(uid);

        if (TryComp<PhysicsComponent>(uid, out var physics))
            _physics.SetBodyStatus(uid, physics, BodyStatus.InAir);

        if (TryComp<MovedByPressureComponent>(uid, out var pressure))
            pressure.Enabled = false;

        _gravity.RefreshWeightless(uid);

        EnsureComp<IntrinsicRadioReceiverComponent>(uid);
        var tx = EnsureComp<IntrinsicRadioTransmitterComponent>(uid);
        tx.Channels.Add(HiveChannel);
        Dirty(uid, tx);
        var active = EnsureComp<ActiveRadioComponent>(uid);
        active.Channels.Add(HiveChannel);
        Dirty(uid, active);
    }

    private void OnHeartStateChanged(EntityUid uid, HeartOfTheSwarmComponent comp, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead || comp.Collapsed)
            return;

        comp.DeathCollapseAt = _timing.CurTime + TimeSpan.FromSeconds(comp.DeathCollapseDelay);
        _popup.PopupEntity("Сердце роя погибает. Рой распадётся через несколько секунд...", uid, uid, PopupType.Large);
    }

    private void OnAwaken(EntityUid uid, HeartOfTheSwarmComponent heart, SwarmAwakenEvent args)
    {
        args.Handled = true;
        if (Deleted(uid))
            return;

        var active = _minions.GetMinions(uid);
        if (active.Count >= heart.MaxMinions)
        {
            _popup.PopupEntity($"Рой уже достиг предела ({heart.MaxMinions} миньонов).", uid, uid);
            return;
        }

        if (!_turf.TryGetTileRef(args.Target, out var tileNullable) || tileNullable is not { } tileRef)
        {
            _popup.PopupEntity("Здесь нечего трансмутировать.", uid, uid);
            return;
        }

        var mapPos = _transform.ToMapCoordinates(args.Target);

        EntityUid? item = null;
        foreach (var ent in _lookup.GetEntitiesInRange(mapPos, 0.5f))
        {
            if (Deleted(ent) || ent == uid || HasComp<SwarmMinionComponent>(ent) || HasComp<SwarmHiveNodeComponent>(ent) || HasComp<GhostComponent>(ent))
                continue;
            if (HasComp<ItemComponent>(ent) && !Transform(ent).Anchored)
            {
                item = ent;
                break;
            }
        }

        EntityUid? wall = null;
        if (item == null)
        {
            foreach (var ent in _lookup.GetEntitiesInRange(mapPos, 0.6f))
            {
                if (Deleted(ent) || ent == uid)
                    continue;
                if (HasComp<WallComponent>(ent))
                {
                    wall = ent;
                    break;
                }
            }
        }

        string proto;
        int cost;
        var infect = false;
        var small = false;

        if (item is { } itemUid)
        {
            (proto, cost) = PickForItem(itemUid);
            infect = proto == "MobXenoParasite";
            small = proto is "MobXenoParasite" or "MobXenoRunner" or "MobXenoLurker";
        }
        else if (wall != null)
        {
            proto = "MobXenoRavager";
            cost = 60;
        }
        else if (HasWeedsNear(mapPos))
        {
            proto = "StructureXenoHiveNode";
            cost = 80;
        }
        else
        {
            proto = "MobXenoDrone";
            cost = 25;
        }

        if (item is { } sourceItem)
        {
            var minion = Spawn(proto, mapPos);
            _minions.SetupMinion(minion, uid, proto, cost, infect, small, sourceItem);
        }
        else if (wall is { } wallUid)
        {
            var wallPos = _transform.GetMapCoordinates(wallUid);
            Spawn("StandAwakenGlow", wallPos);
            QueueDel(wallUid);

            var minion = Spawn(proto, wallPos);
            _minions.SetupMinion(minion, uid, proto, cost, infect, small, null);
        }
        else
        {
            var tileCenter = _turf.GetTileCenter(tileRef);
            if (!_turf.IsSpace(tileRef) && TryComp<MapGridComponent>(tileRef.GridUid, out var grid))
            {
                var lattice = (ContentTileDefinition) _tileDefs["Lattice"];
                _mapSystem.SetTiles(tileRef.GridUid, grid, new List<(Vector2i, Tile)>
                {
                    (tileRef.GridIndices, new Tile(lattice.TileId))
                });
            }

            var tileMap = _transform.ToMapCoordinates(tileCenter);
            var minion = Spawn(proto, tileMap);
            _minions.SetupMinion(minion, uid, proto, cost, infect, small, null);

            if (proto != "StructureXenoHiveNode")
                Spawn("XenoWeeds", tileMap);
        }

        _popup.PopupEntity($"Пробуждение улья: {proto}.", uid, uid);
    }

    private void OnAbsorb(EntityUid uid, HeartOfTheSwarmComponent heart, SwarmAbsorbEvent args)
    {
        args.Handled = true;
        var target = args.Target;
        if (Deleted(target) || target == uid)
            return;

        if (HasComp<SwarmMinionComponent>(target) || HasComp<HeartOfTheSwarmComponent>(target) || HasComp<SwarmHiveNodeComponent>(target))
            return;

        if (TryComp<MobStateComponent>(target, out var state) && _mobState.IsAlive(target, state))
        {
            _popup.PopupEntity("Живая цель сопротивляется поглощению.", uid, uid);
            return;
        }

        var isCorpse = HasComp<MobStateComponent>(target);
        var isFood = HasComp<EdibleComponent>(target);
        if (!isCorpse && !isFood && !HasComp<ItemComponent>(target))
        {
            _popup.PopupEntity("Это нельзя поглотить.", uid, uid);
            return;
        }

        var myPos = _transform.GetMapCoordinates(uid);
        var targetPos = _transform.GetMapCoordinates(target);
        if (myPos.MapId != targetPos.MapId || (myPos.Position - targetPos.Position).Length() > 2.5f)
        {
            _popup.PopupEntity("Цель слишком далеко для поглощения.", uid, uid);
            return;
        }

        QueueDel(target);
        _popup.PopupEntity("Поглощение завершено.", uid, uid);
    }

    private (string Proto, int Cost) PickForItem(EntityUid item)
    {
        var id = (MetaData(item).EntityPrototype?.ID ?? string.Empty).ToLowerInvariant();

        if (HasComp<EdibleComponent>(item) || id.Contains("cloth") || id.Contains("trash") || id.Contains("toy") || id.Contains("paper"))
            return ("MobXenoParasite", 10);

        if (id.Contains("cable") || id.Contains("board") || id.Contains("battery") || id.Contains("cell") || id.Contains("circuit"))
            return ("MobXenoRunner", 20);

        if (id.Contains("glass") || id.Contains("lamp") || id.Contains("light") || id.Contains("bulb"))
            return ("MobXenoLurker", 30);

        if (id.Contains("tank") || id.Contains("canister") || id.Contains("beaker") || id.Contains("bottle") || id.Contains("spray") || id.Contains("reagent"))
            return ("MobXenoSpitter", 35);

        if (id.Contains("sheet") || id.Contains("steel") || id.Contains("locker") || id.Contains("closet") || id.Contains("crate"))
            return ("MobXenoDefender", 45);

        if (id.Contains("generator") || id.Contains("weapon") || id.Contains("gun") || id.Contains("rifle") || id.Contains("smg") || id.Contains("pistol") || id.Contains("sword"))
            return ("MobXenoRavager", 60);

        if (id.Contains("tool") || id.Contains("wrench") || id.Contains("screwdriver") || id.Contains("welder") || id.Contains("crowbar"))
            return ("MobXenoDrone", 25);

        return ("MobXenoParasite", 10);
    }

    private bool HasWeedsNear(MapCoordinates pos)
    {
        foreach (var ent in _lookup.GetEntitiesInRange(pos, 0.5f))
        {
            if (HasComp<XenoWeedsComponent>(ent))
                return true;
        }
        return false;
    }

    private void CollapseSwarm(EntityUid uid, HeartOfTheSwarmComponent heart)
    {
        if (heart.Collapsed)
            return;

        heart.Collapsed = true;
        foreach (var minion in heart.Minions.ToList())
        {
            if (!Deleted(minion))
                _minions.CollapseMinion(minion);
        }
        heart.Minions.Clear();

        // The player's mind stays in the dead stand: the game is always played from the Heart.
        _popup.PopupEntity("Рой распадается: ксеноморфы возвращаются в исходные предметы.", uid, uid, PopupType.Large);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        UpdateHearts();
        UpdateHiveNodes();
    }

    private void UpdateHearts()
    {
        var query = EntityQueryEnumerator<HeartOfTheSwarmComponent>();
        while (query.MoveNext(out var uid, out var heart))
        {
            if (Deleted(uid))
                continue;

            if (!heart.Collapsed && heart.DeathCollapseAt != default && _timing.CurTime >= heart.DeathCollapseAt)
                CollapseSwarm(uid, heart);
        }
    }

    private void UpdateHiveNodes()
    {
        var query = EntityQueryEnumerator<SwarmHiveNodeComponent, TransformComponent>();
        while (query.MoveNext(out var node, out var nodeComp, out _))
        {
            if (Deleted(node))
                continue;
            if (TryComp<SwarmMinionComponent>(node, out var minion) && minion.Collapsing)
                continue;

            var nodePos = _transform.GetMapCoordinates(node);

            if (nodeComp.NextHeal == default)
                nodeComp.NextHeal = _timing.CurTime;
            if (_timing.CurTime >= nodeComp.NextHeal)
            {
                nodeComp.NextHeal = _timing.CurTime + TimeSpan.FromSeconds(1);
                if (IsLivingHeart(nodeComp.Master))
                {
                    var master = nodeComp.Master!.Value;
                    var masterPos = _transform.GetMapCoordinates(master);
                    if (masterPos.MapId == nodePos.MapId &&
                        (masterPos.Position - nodePos.Position).Length() <= nodeComp.HealRange)
                    {
                        _damageable.HealEvenly(master, FixedPoint2.New(-nodeComp.HealPerSecond));
                    }
                }
            }

            if (nodeComp.NextSpawn == default)
                nodeComp.NextSpawn = _timing.CurTime + TimeSpan.FromSeconds(nodeComp.SpawnInterval);
            if (_timing.CurTime >= nodeComp.NextSpawn)
            {
                nodeComp.NextSpawn = _timing.CurTime + TimeSpan.FromSeconds(nodeComp.SpawnInterval);
                if (IsLivingHeart(nodeComp.Master))
                {
                    var master = nodeComp.Master!.Value;
                    if (TryComp<HeartOfTheSwarmComponent>(master, out var heartComp))
                    {
                        var active = _minions.GetMinions(master);
                        if (active.Count < heartComp.MaxMinions)
                        {
                            var offsets = new[]
                            {
                                new Vector2(0.8f, 0f),
                                new Vector2(-0.8f, 0f),
                                new Vector2(0f, 0.8f),
                                new Vector2(0f, -0.8f)
                            };
                            var spawnPos = nodePos.Position + offsets[Random.Shared.Next(offsets.Length)];
                            var parasite = Spawn("MobXenoParasite", new MapCoordinates(spawnPos, nodePos.MapId));
                            _minions.SetupMinion(parasite, master, "MobXenoParasite", 0, true, true, null);
                        }
                    }
                }
            }

            if (nodeComp.NextWeeds == default)
                nodeComp.NextWeeds = _timing.CurTime + TimeSpan.FromSeconds(nodeComp.WeedInterval);
            if (_timing.CurTime >= nodeComp.NextWeeds)
            {
                nodeComp.NextWeeds = _timing.CurTime + TimeSpan.FromSeconds(nodeComp.WeedInterval);
                for (var i = 0; i < 4; i++)
                {
                    var offset = new Vector2(Random.Shared.Next(-2, 3), Random.Shared.Next(-2, 3));
                    var coords = Transform(node).Coordinates.Offset(offset);
                    if (!_turf.TryGetTileRef(coords, out var tileNullable) || tileNullable is not { } tile)
                        continue;
                    if (_turf.IsSpace(tile))
                        continue;
                    var center = _turf.GetTileCenter(tile);
                    var centerMap = _transform.ToMapCoordinates(center);
                    if (HasWeedsNear(centerMap))
                        continue;
                    Spawn("XenoWeeds", centerMap);
                }
            }
        }
    }

    private bool IsLivingHeart(EntityUid? master)
    {
        return master is { } uid &&
               !Deleted(uid) &&
               HasComp<HeartOfTheSwarmComponent>(uid) &&
               TryComp<MobStateComponent>(uid, out var state) &&
               _mobState.IsAlive(uid, state);
    }
}
