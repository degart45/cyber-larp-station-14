using System;
using Content.Shared.Cargo.Components;
using Content.Shared.Chat;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Robust.Server.Player;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server.StationOS;

/// <summary>
/// StationOS ATM: insert cash, say "перевести" to move it to your desktop money.
/// </summary>
public sealed partial class StationOsSystem
{
    private const string AtmTransferPhrase = "перевести";

    private void InitializeAtm()
    {
        SubscribeLocalEvent<StationOsAtmComponent, InteractUsingEvent>(OnAtmInteractUsing);
        SubscribeLocalEvent<MobStateComponent, EntitySpokeEvent>(OnAtmSpoke);
    }

    private void OnAtmInteractUsing(EntityUid uid, StationOsAtmComponent atm, InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (!HasComp<CashComponent>(args.Used) || !TryComp<StackComponent>(args.Used, out var stack))
            return;

        if (!TryGetSession(args.User, out var session))
            return;

        var amount = stack.Count;
        if (amount <= 0)
            return;

        atm.Pending.TryGetValue(session.UserId, out var current);
        atm.Pending[session.UserId] = current + amount;
        QueueDel(args.Used);

        _popup.PopupEntity(
            $"Внесено {amount} $. Скажите «{AtmTransferPhrase}», чтобы зачислить деньги на счёт.",
            args.User,
            args.User);
        args.Handled = true;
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

        var account = _net.GetOrCreateAccount(session.UserId);
        _net.AddMoney(account, total);
        _popup.PopupEntity($"Переведено {total} $. Баланс: {account.Money} $.", uid, uid);
    }
}
