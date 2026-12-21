using Content.Shared.Stands;
using Robust.Client.GameObjects;
using Robust.Shared.Timing;

namespace Content.Client.Stands;

public sealed partial class StandPortalSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<StandPortalOpeningComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var opening, out var sprite))
        {
            if (opening.EndTime <= TimeSpan.Zero || _timing.CurTime < opening.EndTime)
                continue;

            _sprite.LayerSetRsiState((uid, sprite), 0, opening.LoopState);
            opening.EndTime = TimeSpan.Zero;
        }
    }
}
