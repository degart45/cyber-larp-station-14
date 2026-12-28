using Content.Server.Polymorph.Systems;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Nutrition;
using Content.Shared.Popups;
using Content.Shared.Stands;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;

namespace Content.Server.Stands;

/// <summary>
/// Handles eating the xeno heart. The body always turns into a xeno.
/// A worthy eater's mind moves into the Heart of the Swarm stand.
/// </summary>
public sealed partial class XenoHeartAwakeningSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private StandSystem _stands = default!;
    [Dependency] private XenoVirusSystem _virus = default!;
    [Dependency] private PolymorphSystem _polymorph = default!;

    private static readonly SoundPathSpecifier HeartbeatSound = new("/Audio/Effects/radpulse1.ogg");
    private const string XenoPolymorph = "XenoHeartDrone";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<XenoHeartComponent, FullyEatenEvent>(OnHeartEaten);
    }

    private void OnHeartEaten(EntityUid uid, XenoHeartComponent heart, ref FullyEatenEvent args)
    {
        var user = args.User;
        if (Deleted(user))
            return;

        var coords = Transform(user).Coordinates;

        // The eater always becomes a xeno.
        if (!HasComp<DignityComponent>(user))
        {
            Spawn("StandAwakenGlow", coords);
            _audio.PlayPvs(HeartbeatSound, user);
            _popup.PopupEntity("Чужеродная биомасса перестраивает ваше тело. Вы становитесь ксеноморфом!", user, user, PopupType.LargeCaution);

            if (heart.ConvertBodyToXeno)
            {
                var xeno = _polymorph.PolymorphEntity(user, XenoPolymorph);
                if (xeno is { } xenoUid && !Deleted(xenoUid))
                    _virus.Overtake(xenoUid, null);
                else
                    _virus.Overtake(user, null);
            }

            return;
        }

        var stand = _stands.GrantStand(user, StandKind.XenoSwarm);
        if (stand is not { } standUid)
        {
            _popup.PopupEntity("У вас уже есть стенд.", user, user);
            return;
        }

        Spawn("StandAwakenGlow", coords);
        _audio.PlayPvs(HeartbeatSound, user);
        _popup.PopupEntity("Сердце роя пробуждается. Вы чувствуете, как разум перетекает в рой.", user, user, PopupType.Large);

        if (TryComp<HeartOfTheSwarmComponent>(standUid, out var heartComp))
            heartComp.OriginalBody = user;

        if (heart.ConvertBodyToXeno)
        {
            // Overtake the body first so the objective follows the mind into the stand.
            _virus.Overtake(user, standUid);
            _audio.PlayPvs(HeartbeatSound, user);
            _popup.PopupEntity("Ваше прежнее тело обращается в ксеноморфа и подчиняется рою.", standUid, standUid, PopupType.Large);
            RemComp<BlurryVisionComponent>(user);
        }

        if (heart.TransferMindToStand)
            _stands.TakeControlOfStand(user);

        // The old body becomes a xeno ally. The mind is already in the stand.
        if (heart.ConvertBodyToXeno && !Deleted(user))
        {
            var xeno = _polymorph.PolymorphEntity(user, XenoPolymorph);
            if (xeno is { } xenoUid && !Deleted(xenoUid))
                _virus.Overtake(xenoUid, standUid);
        }
    }
}
