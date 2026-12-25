using Content.Shared.Alert.Components;
using Content.Shared.Cyberware.Components;
using Robust.Shared.GameObjects;

namespace Content.Client.Cyberware;

/// <summary>
/// Supplies the red numeric RAM counter for the Blackwall RAM alert. The alert is only
/// shown to Zaslon itself (network form, carrier body or body under temporary control).
/// The counter event is raised on the viewer entity, so it is handled per component.
/// </summary>
public sealed partial class BlackwallClientSystem : EntitySystem
{
    private const string RamAlertId = "BlackwallRam";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ViralAiComponent, GetGenericAlertCounterAmountEvent>(OnViralCounter);
        SubscribeLocalEvent<BlackwallTakeoverComponent, GetGenericAlertCounterAmountEvent>(OnTakeoverCounter);
    }

    private void OnViralCounter(Entity<ViralAiComponent> ent, ref GetGenericAlertCounterAmountEvent args)
    {
        if (args.Handled || args.Alert.ID != RamAlertId)
            return;

        args.Amount = (int) MathF.Ceiling(MathF.Max(0f, ent.Comp.Ram));
    }

    private void OnTakeoverCounter(Entity<BlackwallTakeoverComponent> ent, ref GetGenericAlertCounterAmountEvent args)
    {
        if (args.Handled || args.Alert.ID != RamAlertId)
            return;

        if (!TryGetEntity(ent.Comp.AiEntity, out var ai) || ai == null)
            return;

        if (!TryComp<ViralAiComponent>(ai.Value, out var viral))
            return;

        args.Amount = (int) MathF.Ceiling(MathF.Max(0f, viral.Ram));
    }
}
