using Content.Shared.Access.Components;
using Content.Shared.Buckle;
using Content.Shared.Buckle.Components;
using Content.Shared.PDA;
using Content.Shared.StationOS;
using Content.Shared.Vehicle;
using Content.Shared.Vehicle.Components;
using Content.Shared.Vehicle.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server.StationOS;

/// <summary>
/// Robust#OS AI cars: runtime-only binding to an ID card, unbinding and AI activation.
/// The binding lives in <see cref="StationOsAiCarComponent"/> and is not saved to disk.
/// </summary>
public sealed partial class StationOsSystem
{
    [Dependency] private VehicleSystem _vehicle = default!;
    [Dependency] private SharedBuckleSystem _buckle = default!;

    private void OnAiCarCanRun(Entity<StationOsAiCarComponent> ent, ref VehicleCanRunEvent args)
    {
        // The AI car works only when it is bound and activated, and only its owner can drive it.
        if (!ent.Comp.Active || ent.Comp.BoundUser is null)
        {
            args.CanRun = false;
            return;
        }

        if (args.Vehicle.Comp.Operator is { } operatorUid &&
            (!TryGetSession(operatorUid, out var operatorSession) || operatorSession.UserId != ent.Comp.BoundUser))
        {
            args.CanRun = false;
        }
    }

    private void OnAiCarStrapped(Entity<StationOsAiCarComponent> ent, ref StrappedEvent args)
    {
        var buckle = args.Buckle;
        if (ent.Comp.Active &&
            ent.Comp.BoundUser is not null &&
            TryGetSession(buckle.Owner, out var session) &&
            session.UserId == ent.Comp.BoundUser)
        {
            return;
        }

        // Only the player who bound and activated the car can get in and drive it.
        // Unbuckle on the next tick so the vehicle operator is cleared in any handler order.
        var rider = buckle.Owner;
        Timer.Spawn(0, () =>
        {
            if (!TerminatingOrDeleted(rider))
                _buckle.TryUnbuckle(rider, rider, popup: false);
        });
        _popup.PopupEntity("Сначала привяжите машину к своей ID-карте и активируйте ИИ.", rider, rider);
    }

    private List<StationOsVehicleInfo> BuildVehicleList(NetUserId userId)
    {
        var result = new List<StationOsVehicleInfo>();
        var query = EntityQueryEnumerator<StationOsAiCarComponent>();
        while (query.MoveNext(out var uid, out var ai))
        {
            result.Add(new StationOsVehicleInfo
            {
                Id = uid.ToString(),
                Name = MetaData(uid).EntityName,
                Bound = ai.BoundUser is not null,
                BoundToMe = ai.BoundUser == userId,
                BoundCardName = ai.BoundCardName,
                Active = ai.Active
            });
        }

        return result;
    }

    private bool TryGetCardName(EntityUid term, EntityUid actor, bool isPda, out string cardName)
    {
        cardName = string.Empty;
        if (isPda)
        {
            if (!TryComp<PdaComponent>(term, out var pda) ||
                pda.ContainedId is not { } cardUid ||
                !HasComp<IdCardComponent>(cardUid))
            {
                return false;
            }

            cardName = string.IsNullOrWhiteSpace(pda.OwnerName)
                ? MetaData(cardUid).EntityName
                : pda.OwnerName.Trim();
            return true;
        }

        if (_idCard.TryFindIdCard(actor, out var idCard))
        {
            var fullName = _idCard.GetFullName(idCard.Owner, idCard.Comp);
            cardName = !string.IsNullOrWhiteSpace(fullName)
                ? fullName.Trim()
                : MetaData(idCard.Owner).EntityName;
            return true;
        }

        return false;
    }

    private void HandleVehicleAction(EntityUid term, bool isPda, StationOsUiMessage msg, ICommonSession session, EntityUid actor)
    {
        if (!EntityUid.TryParse(msg.Argument, out var vehicleUid) ||
            !TryComp<StationOsAiCarComponent>(vehicleUid, out var ai))
        {
            SetNotice(term, isPda, "Машина не найдена.");
            return;
        }

        switch (msg.Action)
        {
            case StationOsAction.BindVehicle:
            {
                if (!TryGetCardName(term, actor, isPda, out var cardName))
                {
                    SetNotice(term, isPda, "Вставьте ID-карту в КПК.");
                    return;
                }

                if (ai.BoundUser is not null)
                {
                    SetNotice(term, isPda, "Машина уже привязана к ID-карте.");
                    return;
                }

                ai.BoundUser = session.UserId;
                ai.BoundCardName = cardName;
                ai.Active = false;
                RefreshAiCar(vehicleUid);
                SetNotice(term, isPda, "Машина привязана к ID-карте.");
                break;
            }
            case StationOsAction.UnbindVehicle:
            {
                if (ai.BoundUser != session.UserId)
                {
                    SetNotice(term, isPda, "Машина привязана к другой ID-карте.");
                    return;
                }

                ai.BoundUser = null;
                ai.BoundCardName = string.Empty;
                ai.Active = false;
                RefreshAiCar(vehicleUid);
                SetNotice(term, isPda, "Машина отвязана. Её можно привязать снова.");
                break;
            }
            case StationOsAction.ToggleVehicleAi:
            {
                if (!TryGetCardName(term, actor, isPda, out _))
                {
                    SetNotice(term, isPda, "Вставьте ID-карту в КПК.");
                    return;
                }

                if (ai.BoundUser != session.UserId)
                {
                    SetNotice(term, isPda, "Сначала привяжите машину к своей ID-карте.");
                    return;
                }

                ai.Active = !ai.Active;
                RefreshAiCar(vehicleUid);
                SetNotice(term, isPda, ai.Active ? "ИИ-машина активирована." : "ИИ-машина отключена.");
                break;
            }
        }
    }

    private void RefreshAiCar(EntityUid uid)
    {
        if (TryComp<VehicleComponent>(uid, out var vehicle))
            _vehicle.RefreshCanRun((uid, vehicle));
    }
}
