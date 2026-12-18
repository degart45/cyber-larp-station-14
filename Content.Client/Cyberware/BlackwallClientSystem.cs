using Content.Shared.Alert.Components;
using Content.Shared.Cyberware.Components;
using Robust.Client.Player;
using Robust.Shared.GameObjects;

namespace Content.Client.Cyberware;

/// <summary>
/// Supplies the red numeric RAM counter for the Blackwall RAM alert. The alert is only
/// shown to Zaslon itself (network form, carrier body or body under temporary control).
/// </summary>
public sealed partial class BlackwallClientSystem : EntitySystem
{
    private const string RamAlertId = "BlackwallRam";

    [Dependency] private IPlayerManager _player = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GetGenericAlertCounterAmountEvent>(OnGetAlertCounterAmount);
    }

    private void OnGetAlertCounterAmount(ref GetGenericAlertCounterAmountEvent args)
    {
        if (args.Alert.ID != RamAlertId)
            return;

        if (_player.LocalEntity is not { } uid)
            return;

        ViralAiComponent? viral = null;

        if (TryComp<ViralAiComponent>(uid, out var own))
        {
            viral = own;
        }
        else if (TryComp<BlackwallTakeoverComponent>(uid, out var takeover)
                 && Exists(takeover.AiEntity)
                 && TryComp<ViralAiComponent>(takeover.AiEntity, out var parked))
        {
            viral = parked;
        }

        if (viral == null)
            return;

        args.Amount = (int) MathF.Ceiling(MathF.Max(0f, viral.Ram));
    }
}
