using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Shared.Access.Components;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.PDA;
using Content.Shared.StationOS;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server.StationOS;

/// <summary>
/// Robust#OS marketplace: orders are paid with activity points, bound to the buyer ID card name
/// and delivered from space by a drone. The parcel opens only for that ID card name.
/// </summary>
public sealed partial class StationOsSystem
{
    [Dependency] private SharedTransformSystem _transform = default!;

    private const string DeliveryDroneProto = "StationOsDeliveryDrone";
    private const string DeliveryParcelProto = "StationOsDeliveryParcel";
    private const float DroneSpawnDistance = 80f;

    private sealed record MarketEntry(string Id, string Name, string Description, string Tag, int Price, string Proto);

    private static readonly MarketEntry[] MarketEntries =
    {
        new("medkit", "Аптечка от ушибов", "Набор для лечения ушибов и ран.", "Медицина", 8, "MedkitBruteFilled"),
        new("toolbox", "Ящик с инструментами", "Механический ящик с полным набором инструментов.", "Инструменты", 10, "ToolboxMechanicalFilled"),
        new("belt", "Пояс с инструментами", "Удобный пояс для инженеров и техников.", "Инструменты", 6, "ClothingBeltUtility"),
        new("cable", "Моток провода", "Катушка проводов для ремонта и сборки.", "Материалы", 4, "CableApcStack"),
        new("powercell", "Средняя батарея", "Батарея средней ёмкости для устройств.", "Энергия", 12, "PowerCellMedium"),
        new("analyzer", "Анализатор здоровья", "Портативный сканер состояния организма.", "Медицина", 9, "HandheldHealthAnalyzer"),
        new("duffel", "Карго-сумка", "Большая сумка для переноски грузов.", "Снаряжение", 7, "ClothingBackpackDuffelCargo")
    };

    private void InitializeMarket()
    {
        SubscribeLocalEvent<StationOsDeliveryParcelComponent, ActivateInWorldEvent>(OnParcelActivate);
        SubscribeLocalEvent<StationOsDeliveryParcelComponent, InteractHandEvent>(OnParcelInteractHand);
        SubscribeLocalEvent<StationOsDeliveryParcelComponent, InteractUsingEvent>(OnParcelInteractUsing);
    }

    private static List<StationOsMarketItemInfo> BuildMarketList()
    {
        return MarketEntries.Select(e => new StationOsMarketItemInfo
        {
            Id = e.Id,
            Name = e.Name,
            Description = e.Description,
            Tag = e.Tag,
            Price = e.Price
        }).ToList();
    }

    private List<StationOsDeliveryInfo> BuildDeliveryList(NetUserId userId)
    {
        var result = new List<StationOsDeliveryInfo>();

        var droneQuery = EntityQueryEnumerator<StationOsDeliveryDroneComponent>();
        while (droneQuery.MoveNext(out var uid, out var drone))
        {
            if (drone.BuyerId != userId)
                continue;

            var pos = _transform.GetMapCoordinates(uid);
            var dist = (drone.TargetPosition - pos.Position).Length();
            var eta = (int) Math.Ceiling(dist / Math.Max(1f, drone.Speed));
            result.Add(new StationOsDeliveryInfo
            {
                ItemName = drone.ItemName,
                BuyerName = drone.BuyerName,
                Status = $"Дрон в пути из космоса (~{eta} с)"
            });
        }

        var parcelQuery = EntityQueryEnumerator<StationOsDeliveryParcelComponent>();
        while (parcelQuery.MoveNext(out _, out var parcel))
        {
            if (parcel.OwnerId != userId)
                continue;

            result.Add(new StationOsDeliveryInfo
            {
                ItemName = parcel.ItemName,
                BuyerName = parcel.OwnerName,
                Status = "Доставлено, ожидает получения по ID-карте"
            });
        }

        return result;
    }

    private void HandleMarketAction(EntityUid term, bool isPda, StationOsUiMessage msg, ICommonSession session, EntityUid actor)
    {
        var entry = MarketEntries.FirstOrDefault(e => e.Id == msg.Argument);
        if (entry == null)
        {
            SetNotice(term, isPda, "Товар не найден.");
            return;
        }

        if (!TryGetCardName(term, actor, isPda, out var cardName))
        {
            SetNotice(term, isPda, "Вставьте ID-карту: доставка привязывается к имени на карте.");
            return;
        }

        var account = _net.GetOrCreateAccount(session.UserId);
        if (account.ActivityPoints < entry.Price)
        {
            SetNotice(term, isPda, $"Недостаточно очков активности. Нужно {entry.Price}, есть {account.ActivityPoints}.");
            return;
        }

        account.ActivityPoints -= entry.Price;
        _net.Save();

        var target = !Deleted(actor) ? actor : term;
        var dropCoords = _transform.GetMapCoordinates(target);
        var spawnPos = new MapCoordinates(dropCoords.Position + new Vector2(0f, DroneSpawnDistance), dropCoords.MapId);
        var drone = Spawn(DeliveryDroneProto, spawnPos);
        var droneComp = EnsureComp<StationOsDeliveryDroneComponent>(drone);
        droneComp.BuyerId = session.UserId;
        droneComp.BuyerName = cardName;
        droneComp.ItemProto = entry.Proto;
        droneComp.ItemName = entry.Name;
        droneComp.DropAnchor = target;
        droneComp.TargetMap = dropCoords.MapId;
        droneComp.TargetPosition = dropCoords.Position;

        SetNotice(term, isPda, $"Заказ «{entry.Name}» оформлен. Дрон вылетел из космоса, посылка привязана к ID: {cardName}.");
    }

    private void UpdateMarketDeliveries(float frameTime)
    {
        var query = EntityQueryEnumerator<StationOsDeliveryDroneComponent>();
        while (query.MoveNext(out var uid, out var drone))
        {
            if (Deleted(uid))
                continue;

            var pos = _transform.GetMapCoordinates(uid);
            if (pos.MapId != drone.TargetMap)
            {
                QueueDel(uid);
                continue;
            }

            var delta = drone.TargetPosition - pos.Position;
            var dist = delta.Length();
            var step = drone.Speed * frameTime;
            if (dist > step)
            {
                var newPos = pos.Position + delta.Normalized() * step;
                _transform.SetMapCoordinates(uid, new MapCoordinates(newPos, pos.MapId));
                _transform.SetWorldRotation(uid, delta.ToWorldAngle());
                continue;
            }

            EntityCoordinates dropCoords;
            if (!Deleted(drone.DropAnchor))
                dropCoords = Transform(drone.DropAnchor).Coordinates;
            else
                dropCoords = _transform.ToCoordinates(new MapCoordinates(drone.TargetPosition, drone.TargetMap));

            var parcel = Spawn(DeliveryParcelProto, dropCoords);
            var parcelComp = EnsureComp<StationOsDeliveryParcelComponent>(parcel);
            parcelComp.OwnerId = drone.BuyerId;
            parcelComp.OwnerName = drone.BuyerName;
            parcelComp.ItemName = drone.ItemName;
            parcelComp.Items.Add(drone.ItemProto);

            if (_players.TryGetSessionById(drone.BuyerId, out var buyerSession) &&
                buyerSession.AttachedEntity is { } buyerEnt &&
                !Deleted(buyerEnt))
            {
                _popup.PopupEntity(
                    $"Дрон доставил заказ: {drone.ItemName}. Посылка привязана к ID-карте {drone.BuyerName}.",
                    buyerEnt,
                    buyerEnt);
            }

            QueueDel(uid);
        }
    }

    private void OnParcelActivate(EntityUid uid, StationOsDeliveryParcelComponent comp, ActivateInWorldEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        TryOpenParcelWithActorCard(uid, comp, args.User);
    }

    private void OnParcelInteractHand(EntityUid uid, StationOsDeliveryParcelComponent comp, InteractHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        TryOpenParcelWithActorCard(uid, comp, args.User);
    }

    private void TryOpenParcelWithActorCard(EntityUid uid, StationOsDeliveryParcelComponent comp, EntityUid user)
    {
        string? name = null;
        if (_idCard.TryFindIdCard(user, out var idCard))
        {
            var fullName = _idCard.GetFullName(idCard.Owner, idCard.Comp);
            if (!string.IsNullOrWhiteSpace(fullName))
                name = fullName.Trim();
            else if (TryComp<PdaComponent>(idCard.Owner, out var pda) && !string.IsNullOrWhiteSpace(pda.OwnerName))
                name = pda.OwnerName.Trim();
        }

        name ??= MetaData(user).EntityName;
        if (!NameMatches(comp.OwnerName, name))
        {
            _popup.PopupEntity($"Посылка привязана к ID-карте: {comp.OwnerName}. Ваша ID: {name}.", user, user);
            return;
        }

        OpenParcel(uid, comp, user);
    }

    private void OnParcelInteractUsing(EntityUid uid, StationOsDeliveryParcelComponent comp, InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        var used = args.Used;
        string? name = null;
        if (TryComp<IdCardComponent>(used, out var id))
        {
            var fullName = _idCard.GetFullName(used, id);
            if (!string.IsNullOrWhiteSpace(fullName))
                name = fullName.Trim();
        }
        else if (TryComp<PdaComponent>(used, out var pda))
        {
            if (!string.IsNullOrWhiteSpace(pda.OwnerName))
                name = pda.OwnerName.Trim();
            else if (pda.ContainedId is { } containedId &&
                     TryComp<IdCardComponent>(containedId, out var containedCard))
            {
                var containedName = _idCard.GetFullName(containedId, containedCard);
                if (!string.IsNullOrWhiteSpace(containedName))
                    name = containedName.Trim();
            }
        }

        if (name == null)
            return;

        args.Handled = true;
        if (!NameMatches(comp.OwnerName, name))
        {
            _popup.PopupEntity($"Посылка привязана к ID-карте: {comp.OwnerName}. Ваша ID: {name}.", args.User, args.User);
            return;
        }

        OpenParcel(uid, comp, args.User);
    }

    private static bool NameMatches(string ownerName, string cardName)
    {
        return string.Equals(ownerName.Trim(), cardName.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private void OpenParcel(EntityUid uid, StationOsDeliveryParcelComponent comp, EntityUid user)
    {
        var coords = Transform(uid).Coordinates;
        foreach (var proto in comp.Items)
            Spawn(proto, coords);

        _popup.PopupEntity($"Посылка вскрыта. Внутри: {comp.ItemName}.", user, user);
        QueueDel(uid);
    }
}
