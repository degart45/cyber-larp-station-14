using Content.Server.Administration;
using Content.Server.Administration.Logs;
using Content.Server.Popups;
using Content.Shared.Administration;
using Content.Shared.Database;
using Content.Shared.Popups;
using Robust.Server.Player;
using Robust.Shared.Console;

namespace Content.Server.StationOS;

[AdminCommand(AdminFlags.Admin)]
public sealed partial class CcMoneyCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;

    public string Command => "ccmoney";
    public string Description => "Выдаёт кредиты игроку от имени Центрального командования.";
    public string Help => "Использование: ccmoney <ник игрока> <сумма> [причина]";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length < 2)
        {
            shell.WriteError(Help);
            return;
        }

        if (!_players.TryGetSessionByUsername(args[0], out var session))
        {
            shell.WriteError($"Игрок {args[0]} не найден.");
            return;
        }

        if (!int.TryParse(args[1], out var amount) || amount <= 0 || amount > 1000000)
        {
            shell.WriteError("Сумма должна быть целым числом от 1 до 1000000.");
            return;
        }

        var net = _entManager.System<StationNetSystem>();
        var account = _entManager.System<StationOsSystem>().GetOrCreateActorAccount(session);
        net.AddMoney(account, amount);

        var reason = args.Length > 2 ? string.Join(' ', args[2..]) : string.Empty;
        var hasReason = !string.IsNullOrWhiteSpace(reason);

        var message = $"Центральное командование перевело вам {amount} кр.";
        if (hasReason)
            message += $" Причина: {reason}";

        if (session.AttachedEntity is { Valid: true } ent)
            _entManager.System<PopupSystem>().PopupEntity(message, ent, ent);

        _adminLogger.Add(LogType.AdminCommands, LogImpact.Medium,
            $"{shell.Player?.Name ?? "LOCAL"} gave {amount} credits to {session.Name} from Central Command.");
        shell.WriteLine($"Выдано {amount} кр. игроку {session.Name}. Баланс: {account.Money} кр.");
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length switch
        {
            1 => CompletionResult.FromHintOptions(CompletionHelper.SessionNames(players: _players), "Ник игрока"),
            2 => CompletionResult.FromHint("Сумма"),
            _ => CompletionResult.Empty
        };
    }
}
