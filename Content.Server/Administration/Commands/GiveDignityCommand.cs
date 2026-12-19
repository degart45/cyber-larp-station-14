using Content.Server.Popups;
using Content.Shared.Administration;
using Content.Shared.Stands;
using Robust.Shared.Console;

namespace Content.Server.Administration.Commands;

[AdminCommand(AdminFlags.Admin)]
public sealed partial class GiveDignityCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entManager = default!;

    public string Command => "givedignity";
    public string Description => "Gives the dignity component to the target player (or to yourself without arguments).";
    public string Help => "Usage: givedignity [netEntity]";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        EntityUid target;

        if (args.Length > 0)
        {
            if (!NetEntity.TryParse(args[0], out var net) || !_entManager.TryGetEntity(net, out var targetEnt))
            {
                shell.WriteError("Invalid entity.");
                return;
            }

            target = targetEnt.Value;
        }
        else if (shell.Player?.AttachedEntity is { Valid: true } attached)
        {
            target = attached;
        }
        else
        {
            shell.WriteError("No target.");
            return;
        }

        _entManager.EnsureComponent<DignityComponent>(target);
        _entManager.System<PopupSystem>().PopupEntity("Вы получили достоинство.", target, target);
    }
}
