using System.Linq;
using Content.Server.Chat.Systems;
using Content.Server.Mind;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage.Systems;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.Popups;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.Stands;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Stands;

/// <summary>
/// Two-stage xeno virus: incubation (cough, blur, curable with Cryptobiolin) and
/// overtaking (faction becomes Xeno, hive radio, swarm objective, all treatments).
/// </summary>
public sealed partial class XenoVirusSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private NpcFactionSystem _npcFaction = default!;
    [Dependency] private BlurryVisionSystem _blurry = default!;

    private static readonly ProtoId<RadioChannelPrototype> HiveChannel = "XenoHive";
    private static readonly ProtoId<NpcFactionPrototype> XenoFaction = "Xeno";
    private static readonly ProtoId<NpcFactionPrototype> CrewFaction = "NanoTrasen";
    private static readonly ProtoId<ReagentPrototype> CryptobiolinReagent = "Cryptobiolin";
    private static readonly ProtoId<ReagentPrototype> EpinephrineReagent = "Epinephrine";
    private const string SwarmObjectiveProto = "XenoSwarmProtectObjective";
    private const float ExposureSeconds = 15f;

    private readonly Dictionary<EntityUid, TimeSpan> _weedExposure = new();
    private TimeSpan _nextExposureUpdate;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HeartOfTheSwarmComponent, SwarmInjectSporeEvent>(OnInjectSpore);
    }

    public bool Infect(EntityUid target, EntityUid? master)
    {
        if (Deleted(target) || HasComp<XenoVirusComponent>(target) || IsXeno(target))
            return false;

        if (!HasComp<MobStateComponent>(target))
            return false;

        var virus = EnsureComp<XenoVirusComponent>(target);
        virus.Stage = XenoVirusStage.Incubation;
        virus.StageStart = _timing.CurTime;
        virus.Master = master;
        virus.Applied = false;
        virus.NextCough = _timing.CurTime + TimeSpan.FromSeconds(virus.CoughInterval);

        _blurry.SetBlur(target, 1.5f);

        _popup.PopupEntity("Вам вводят ксено-вирус. Кашель и помехи — первые признаки заражения.", target, target, PopupType.MediumCaution);
        return true;
    }

    public void Overtake(EntityUid target, EntityUid? master, XenoVirusComponent? virus = null)
    {
        if (Deleted(target) || !HasComp<MobStateComponent>(target))
            return;

        virus ??= EnsureComp<XenoVirusComponent>(target);
        virus.Stage = XenoVirusStage.Overtaken;
        virus.StageStart = _timing.CurTime;
        virus.Master = master;

        if (!virus.Applied)
            ApplyOvertaken(target, virus);
    }

    private void ApplyOvertaken(EntityUid uid, XenoVirusComponent virus)
    {
        virus.Applied = true;

        _npcFaction.ClearFactions(uid);
        _npcFaction.AddFaction(uid, XenoFaction);

        if (TryComp<BlurryVisionComponent>(uid, out var blur) && blur.Magnitude <= 2f)
            RemComp<BlurryVisionComponent>(uid);

        EnsureComp<IntrinsicRadioReceiverComponent>(uid);
        var transmitter = EnsureComp<IntrinsicRadioTransmitterComponent>(uid);
        transmitter.Channels.Add(HiveChannel);
        Dirty(uid, transmitter);
        var active = EnsureComp<ActiveRadioComponent>(uid);
        active.Channels.Add(HiveChannel);
        Dirty(uid, active);

        if (TryComp<MindContainerComponent>(uid, out var mindContainer) && mindContainer.Mind is { } mindId &&
            TryComp<MindComponent>(mindId, out var mind))
        {
            _mind.TryAddObjective(mindId, mind, SwarmObjectiveProto);
        }

        _popup.PopupEntity("Рой порабощает ваш разум. Вы теперь часть Улья.", uid, uid, PopupType.LargeCaution);
    }

    public bool Cure(EntityUid uid, XenoVirusComponent? virus = null)
    {
        if (Deleted(uid) || !Resolve(uid, ref virus, false))
            return false;

        if (TryComp<BlurryVisionComponent>(uid, out var blur) && blur.Magnitude <= 2.5f)
            RemComp<BlurryVisionComponent>(uid);

        _npcFaction.ClearFactions(uid);
        _npcFaction.AddFaction(uid, CrewFaction);

        if (TryComp<IntrinsicRadioTransmitterComponent>(uid, out var transmitter))
        {
            transmitter.Channels.Remove(HiveChannel);
            Dirty(uid, transmitter);
        }
        if (TryComp<ActiveRadioComponent>(uid, out var active))
        {
            active.Channels.Remove(HiveChannel);
            Dirty(uid, active);
        }
        if (TryComp<IntrinsicRadioTransmitterComponent>(uid, out var tx) && tx.Channels.Count == 0)
        {
            RemComp<IntrinsicRadioReceiverComponent>(uid);
            RemComp<IntrinsicRadioTransmitterComponent>(uid);
            RemComp<ActiveRadioComponent>(uid);
        }

        if (TryComp<MindContainerComponent>(uid, out var mindContainer) && mindContainer.Mind is { } mindId &&
            TryComp<MindComponent>(mindId, out var mind))
        {
            for (var i = mind.Objectives.Count - 1; i >= 0; i--)
            {
                var objective = mind.Objectives[i];
                if (!Deleted(objective) && MetaData(objective).EntityPrototype?.ID == SwarmObjectiveProto)
                    _mind.TryRemoveObjective(mindId, mind, i);
            }
        }

        RemComp<XenoVirusComponent>(uid);
        _weedExposure.Remove(uid);
        _popup.PopupEntity("Ксено-вирус вылечен. Чужеродная био-сигнатура исчезла.", uid, uid, PopupType.Medium);
        return true;
    }

    private void OnInjectSpore(EntityUid uid, HeartOfTheSwarmComponent heart, SwarmInjectSporeEvent args)
    {
        args.Handled = true;
        var target = args.Target;
        if (Deleted(target) || target == uid)
            return;

        var myPos = _transform.GetMapCoordinates(uid);
        var targetPos = _transform.GetMapCoordinates(target);
        if (myPos.MapId != targetPos.MapId || (myPos.Position - targetPos.Position).Length() > 3f)
        {
            _popup.PopupEntity("Цель слишком далеко для внедрения споры.", uid, uid);
            return;
        }

        if (IsXeno(target) || HasComp<XenoVirusComponent>(target))
        {
            _popup.PopupEntity("Цель уже связана с роем.", uid, uid);
            return;
        }

        if (Infect(target, uid))
            _popup.PopupEntity("Спора внедрена в цель.", uid, uid);
        else
            _popup.PopupEntity("Спора не может прижиться в этой цели.", uid, uid);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        UpdateWeedExposure();

        var query = EntityQueryEnumerator<XenoVirusComponent>();
        while (query.MoveNext(out var uid, out var virus))
        {
            if (Deleted(uid))
                continue;

            if (!TryComp<MobStateComponent>(uid, out var mobState) || !_mobState.IsAlive(uid, mobState))
                continue;

            if (virus.Stage == XenoVirusStage.Incubation)
            {
                if (_timing.CurTime >= virus.StageStart + TimeSpan.FromSeconds(virus.IncubationSeconds))
                {
                    Overtake(uid, virus.Master, virus);
                    continue;
                }

                if (_timing.CurTime >= virus.NextCough)
                {
                    virus.NextCough = _timing.CurTime + TimeSpan.FromSeconds(virus.CoughInterval);
                    _chat.TryEmoteWithChat(uid, "Cough");
                }

                if (GetBloodReagent(uid, CryptobiolinReagent) >= 5f)
                    Cure(uid, virus);
            }
            else
            {
                if (!virus.Applied)
                    ApplyOvertaken(uid, virus);

                if (GetBloodReagent(uid, CryptobiolinReagent) >= 10f &&
                    GetBloodReagent(uid, EpinephrineReagent) >= 10f)
                {
                    Cure(uid, virus);
                    continue;
                }

                if (_timing.CurTime >= virus.NextRegen)
                {
                    virus.NextRegen = _timing.CurTime + TimeSpan.FromSeconds(1);
                    if (IsOnWeeds(uid))
                        _damageable.HealEvenly(uid, FixedPoint2.New(-virus.RegenPerSecond));
                }
            }
        }
    }

    private void UpdateWeedExposure()
    {
        if (_timing.CurTime < _nextExposureUpdate)
            return;

        _nextExposureUpdate = _timing.CurTime + TimeSpan.FromSeconds(1);

        var found = new HashSet<EntityUid>();
        var weedQuery = EntityQueryEnumerator<XenoWeedsComponent>();
        while (weedQuery.MoveNext(out var weed, out _))
        {
            if (Deleted(weed))
                continue;

            var weedPos = _transform.GetMapCoordinates(weed);
            foreach (var ent in _lookup.GetEntitiesInRange(weedPos, 0.5f))
            {
                if (Deleted(ent) || ent == weed)
                    continue;
                if (!TryComp<MobStateComponent>(ent, out var state) || !_mobState.IsAlive(ent, state))
                    continue;
                if (HasComp<XenoVirusComponent>(ent) || IsXeno(ent) || HasComp<SwarmMinionComponent>(ent) || HasComp<HeartOfTheSwarmComponent>(ent))
                    continue;
                found.Add(ent);
            }
        }

        foreach (var ent in found)
        {
            var time = _weedExposure.TryGetValue(ent, out var current) ? current : TimeSpan.Zero;
            time += TimeSpan.FromSeconds(1);
            if (time >= TimeSpan.FromSeconds(ExposureSeconds))
            {
                _weedExposure.Remove(ent);
                Infect(ent, null);
            }
            else
            {
                _weedExposure[ent] = time;
            }
        }

        foreach (var ent in _weedExposure.Keys.ToList())
        {
            if (!found.Contains(ent))
                _weedExposure.Remove(ent);
        }
    }

    private bool IsOnWeeds(EntityUid uid)
    {
        var pos = _transform.GetMapCoordinates(uid);
        foreach (var ent in _lookup.GetEntitiesInRange(pos, 0.5f))
        {
            if (HasComp<XenoWeedsComponent>(ent))
                return true;
        }
        return false;
    }

    private float GetBloodReagent(EntityUid uid, ProtoId<ReagentPrototype> reagent)
    {
        if (!TryComp<BloodstreamComponent>(uid, out var bloodstream))
            return 0f;

        if (!_solutions.TryGetSolution(uid, bloodstream.BloodSolutionName, out _, out var solution))
            return 0f;

        return solution.GetTotalPrototypeQuantity(reagent).Float();
    }

    private bool IsXeno(EntityUid uid)
    {
        return _npcFaction.IsMember(uid, XenoFaction);
    }
}
