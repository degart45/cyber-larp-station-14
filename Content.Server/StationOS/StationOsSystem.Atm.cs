using System;
using System.Collections.Generic;
using System.Linq;
using Content.Shared.Access.Components;
using Content.Shared.Cargo.Components;
using Content.Shared.Chat;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.StationOS;
using Content.Shared.UserInterface;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server.StationOS;

/// <summary>
/// StationOS terminals: ATMs (deposit cash, withdraw credits with PIN) and fine/service
/// terminals whose payments go to the Security department budget. Department ATMs work
/// only for employees of the matching department.
/// </summary>
public sealed partial class StationOsSystem
{
    [Dependency] private SharedStackSystem _stack = default!;

    private const string AtmTransferPhrase = "перевести";
    private const string CashProto = "SpaceCash";

    private sealed record TerminalOption(string Id, string Name, string Description, int Price);

    private static readonly TerminalOption[] FineOptions =
    {
        new("fine_minor", "Штраф: мелкое нарушение", "Оплата штрафа за мелкое правонарушение.", 25),
        new("fine_medium", "Штраф: среднее нарушение", "Оплата штрафа за нарушение средней тяжести.", 50),
        new("fine_major", "Штраф: тяжкое нарушение", "Оплата штрафа за тяжкое нарушение.", 100),
        new("service_permit", "Разрешение на оружие", "Оформление разрешения на ношение оружия.", 75),
        new("service_docs", "Копия документов", "Получение заверенной копии документов.", 10),
        new("service_escort", "Сопровождение СБ", "Заказ сопровождения сотрудником СБ.", 30)
    };

    private void InitializeAtm()
    {
        SubscribeLocalEvent<StationOsAtmComponent, InteractUsingEvent>(OnAtmInteractUsing);
        SubscribeLocalEvent<MobStateComponent, EntitySpokeEvent>(OnAtmSpoke);

        SubscribeLocalEvent<StationOsAtmComponent, InteractHandEvent>(OnAtmInteractHand);
        SubscribeLocalEvent<StationOsAtmComponent, BoundUIOpenedEvent>(OnAtmOpened);
        SubscribeLocalEvent<StationOsAtmComponent, StationOsTerminalMessage>(OnAtmMessage);

        SubscribeLocalEvent<StationOsFineTerminalComponent, InteractHandEvent>(OnFineInteractHand);
        SubscribeLocalEvent<StationOsFineTerminalComponent, BoundUIOpenedEvent>(OnFineOpened);
        SubscribeLocalEvent<StationOsFineTerminalComponent, StationOsTerminalMessage>(OnFineMessage);
    }

    #region ATM cash deposit

    private void OnAtmInteractUsing(EntityUid uid, StationOsAtmComponent atm, InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (!HasComp<CashComponent>(args.Used) || !TryComp<StackComponent>(args.Used, out var stack))
            return;

        if (!TryGetSession(args.User, out var session))
            return;

        if (!HasAtmAccess(atm, args.User, out var accessError))
        {
            _popup.PopupEntity(accessError, args.User, args.User);
            args.Handled = true;
            return;
        }

        var amount = stack.Count;
        if (amount <= 0)
            return;

        atm.Pending.TryGetValue(session.UserId, out var current);
        atm.Pending[session.UserId] = current + amount;
        QueueDel(args.Used);

        _popup.PopupEntity(
            $"Внесено {amount} кр. Скажите «{AtmTransferPhrase}», чтобы зачислить деньги на счёт.",
            args.User,
            args.User);
        args.Handled = true;
        if (_ui.IsUiOpen(uid, StationOsTerminalUiKey.Key, args.User))
            UpdateAtmUi(uid, atm, args.User, string.Empty);
    }

    private void OnAtmSpoke(EntityUid uid, MobStateComponent mob, EntitySpokeEvent args)
    {
        if (string.IsNullOrWhiteSpace(args.Message) ||
            !string.Equals(args.Message.Trim(), AtmTransferPhrase, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!TryGetSession(uid, out var session))
            return;

        var total = 0;
        var query = EntityQueryEnumerator<StationOsAtmComponent>();
        while (query.MoveNext(out _, out var atm))
        {
            if (!atm.Pending.TryGetValue(session.UserId, out var pending))
                continue;

            total += pending;
            atm.Pending.Remove(session.UserId);
        }

        if (total <= 0)
        {
            _popup.PopupEntity("Нет внесённых денег для перевода.", uid, uid);
            return;
        }

        var account = GetOrCreateActorAccount(session);
        _net.AddMoney(account, total);
        _popup.PopupEntity($"Переведено {total} кр. Баланс: {account.Money} кр.", uid, uid);
    }

    #endregion

    #region ATM UI

    private void OnAtmInteractHand(EntityUid uid, StationOsAtmComponent comp, InteractHandEvent args)
    {
        _ui.TryOpenUi(uid, StationOsTerminalUiKey.Key, args.User);
    }

    private void OnAtmOpened(EntityUid uid, StationOsAtmComponent comp, BoundUIOpenedEvent args)
    {
        if (!args.UiKey.Equals(StationOsTerminalUiKey.Key))
            return;
        UpdateAtmUi(uid, comp, args.Actor, string.Empty);
    }

    private void OnAtmMessage(EntityUid uid, StationOsAtmComponent comp, StationOsTerminalMessage msg)
    {
        if (!TryGetSession(msg.Actor, out var session))
            return;

        var notice = string.Empty;
        if (msg.Action == StationOsTerminalAction.Withdraw)
        {
            var account = GetOrCreateActorAccount(session);
            notice = HandleWithdraw(uid, comp, account, msg);
        }

        UpdateAtmUi(uid, comp, msg.Actor, notice);
    }

    private string HandleWithdraw(EntityUid uid, StationOsAtmComponent comp, StationOsAccount account, StationOsTerminalMessage msg)
    {
        if (!TryGetCardAndDepartments(msg.Actor, out var cardName, out var departments))
            return "Приложите ID-карту к терминалу.";

        if (!string.IsNullOrEmpty(comp.Department) && !departments.Contains(comp.Department))
            return $"Нет доступа: банкомат отдела «{GetDepartmentName(comp.Department)}».";

        if (string.IsNullOrEmpty(account.Pin))
            return "PIN-код не задан. Задайте его в приложении «Банк».";

        if (!_net.VerifyPin(account, msg.Text))
            return "Неверный PIN-код.";

        var amount = msg.Value;
        if (amount <= 0)
            return "Введите сумму для снятия.";

        if (amount > account.Money)
            return $"Недостаточно кредитов. Баланс: {account.Money} кр.";

        account.Money -= amount;
        _net.Save();

        var spawnCoords = _transform.GetMapCoordinates(Exists(msg.Actor) ? msg.Actor : uid);
        var cash = Spawn(CashProto, spawnCoords);
        if (TryComp<StackComponent>(cash, out var stack))
            _stack.SetCount((cash, stack), amount);

        return $"Снято {amount} кр. Баланс: {account.Money} кр. ({cardName})";
    }

    private void UpdateAtmUi(EntityUid uid, StationOsAtmComponent comp, EntityUid actor, string notice)
    {
        if (!_ui.IsUiOpen(uid, StationOsTerminalUiKey.Key, actor))
            return;

        var state = BuildBaseTerminalState(actor, StationOsTerminalKind.Atm, "Банкомат", comp.Department, out var account, out var accessDenied);
        if (account != null && TryGetSession(actor, out var session))
        {
            comp.Pending.TryGetValue(session.UserId, out var pending);
            state.Pending = pending;
            state.Balance = account.Money;
        }
        state.DepartmentBalance = _net.GetDepartmentBalance(StationNetSystem.SecurityDepartment);
        if (string.IsNullOrEmpty(notice) && accessDenied)
            notice = "Банкомат обслуживает только сотрудников этого отдела.";
        state.Notice = notice;
        _ui.SetUiState(uid, StationOsTerminalUiKey.Key, state);
    }

    #endregion

    #region Fine / service terminal

    private void OnFineInteractHand(EntityUid uid, StationOsFineTerminalComponent comp, InteractHandEvent args)
    {
        _ui.TryOpenUi(uid, StationOsTerminalUiKey.Key, args.User);
    }

    private void OnFineOpened(EntityUid uid, StationOsFineTerminalComponent comp, BoundUIOpenedEvent args)
    {
        if (!args.UiKey.Equals(StationOsTerminalUiKey.Key))
            return;
        UpdateFineUi(uid, args.Actor, string.Empty);
    }

    private void OnFineMessage(EntityUid uid, StationOsFineTerminalComponent comp, StationOsTerminalMessage msg)
    {
        if (!TryGetSession(msg.Actor, out var session))
            return;

        var notice = string.Empty;
        if (msg.Action == StationOsTerminalAction.PayOption)
        {
            var account = GetOrCreateActorAccount(session);
            notice = HandleFinePayment(account, msg);
        }

        UpdateFineUi(uid, msg.Actor, notice);
    }

    private string HandleFinePayment(StationOsAccount account, StationOsTerminalMessage msg)
    {
        var option = FineOptions.FirstOrDefault(o => o.Id == msg.Argument);
        if (option == null)
            return "Услуга не найдена.";

        if (!TryGetCardAndDepartments(msg.Actor, out _, out _))
            return "Приложите ID-карту к терминалу.";

        if (string.IsNullOrEmpty(account.Pin))
            return "PIN-код не задан. Задайте его в приложении «Банк».";

        if (!_net.VerifyPin(account, msg.Text))
            return "Неверный PIN-код.";

        if (account.Money < option.Price)
            return $"Недостаточно кредитов. Нужно {option.Price}, есть {account.Money}.";

        account.Money -= option.Price;
        _net.AddDepartmentBalance(StationNetSystem.SecurityDepartment, option.Price);
        _net.Save();
        return $"Оплачено: {option.Name} ({option.Price} кр.). Деньги зачислены в фонд СБ. Баланс: {account.Money} кр.";
    }

    private void UpdateFineUi(EntityUid uid, EntityUid actor, string notice)
    {
        if (!_ui.IsUiOpen(uid, StationOsTerminalUiKey.Key, actor))
            return;

        var state = BuildBaseTerminalState(actor, StationOsTerminalKind.FineTerminal, "Терминал штрафов и услуг", string.Empty, out var account, out _);
        if (account != null)
            state.Balance = account.Money;
        state.DepartmentBalance = _net.GetDepartmentBalance(StationNetSystem.SecurityDepartment);
        foreach (var option in FineOptions)
        {
            state.Options.Add(new StationOsTerminalOptionInfo
            {
                Id = option.Id,
                Name = option.Name,
                Description = option.Description,
                Price = option.Price
            });
        }
        if (string.IsNullOrEmpty(notice))
            notice = state.Notice;
        state.Notice = notice;
        _ui.SetUiState(uid, StationOsTerminalUiKey.Key, state);
    }

    #endregion

    #region Helpers

    private StationOsTerminalState BuildBaseTerminalState(
        EntityUid actor,
        StationOsTerminalKind kind,
        string title,
        string department,
        out StationOsAccount? account,
        out bool accessDenied)
    {
        account = null;
        accessDenied = false;
        var state = new StationOsTerminalState
        {
            Kind = kind,
            Title = title,
            DepartmentName = GetDepartmentName(department),
            DepartmentBalance = _net.GetDepartmentBalance(StationNetSystem.SecurityDepartment)
        };

        if (!TryGetSession(actor, out var session))
        {
            state.Notice = "Не удалось определить учётную запись.";
            return state;
        }

        account = GetOrCreateActorAccount(session);
        state.Balance = account.Money;
        if (TryGetCardAndDepartments(actor, out var cardName, out var departments))
        {
            state.HasCard = true;
            state.CardName = cardName;
            if (!string.IsNullOrEmpty(department) && !departments.Contains(department))
                accessDenied = true;
        }
        else
        {
            state.Notice = "Приложите ID-карту к терминалу.";
        }

        return state;
    }

    private bool HasAtmAccess(StationOsAtmComponent atm, EntityUid actor, out string error)
    {
        error = string.Empty;
        if (string.IsNullOrEmpty(atm.Department))
            return true;

        if (!TryGetCardAndDepartments(actor, out _, out var departments))
        {
            error = "Приложите ID-карту: банкомат обслуживает только сотрудников этого отдела.";
            return false;
        }

        if (!departments.Contains(atm.Department))
        {
            error = $"Нет доступа: банкомат отдела «{GetDepartmentName(atm.Department)}».";
            return false;
        }

        return true;
    }

    private bool TryGetCardAndDepartments(EntityUid actor, out string cardName, out List<string> departments)
    {
        cardName = string.Empty;
        departments = new List<string>();
        if (!_idCard.TryFindIdCard(actor, out var idCard))
            return false;

        cardName = !string.IsNullOrWhiteSpace(idCard.Comp.FullName)
            ? idCard.Comp.FullName!
            : idCard.Comp.LocalizedJobTitle ?? string.Empty;
        departments = idCard.Comp.JobDepartments.Select(d => d.ToString()).ToList();
        return true;
    }

    #endregion
}
