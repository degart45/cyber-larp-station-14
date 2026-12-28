using Content.Server.Objectives.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Objectives.Components;
using Content.Shared.Stands;

namespace Content.Server.Objectives.Systems;

/// <summary>
/// Progress for the swarm objective: 1 while the Heart of the Swarm is alive, 0 when it dies.
/// </summary>
public sealed partial class SwarmHeartConditionSystem : EntitySystem
{
    [Dependency] private MobStateSystem _mobState = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SwarmHeartConditionComponent, ObjectiveGetProgressEvent>(OnGetProgress);
    }

    private void OnGetProgress(EntityUid uid, SwarmHeartConditionComponent comp, ref ObjectiveGetProgressEvent args)
    {
        var query = EntityQueryEnumerator<HeartOfTheSwarmComponent, MobStateComponent>();
        while (query.MoveNext(out var heart, out _, out var mobState))
        {
            if (!Deleted(heart) && _mobState.IsAlive(heart, mobState))
            {
                args.Progress = 1f;
                return;
            }
        }

        args.Progress = 0f;
    }
}
