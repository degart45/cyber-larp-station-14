namespace Content.Server.Stands;

/// <summary>
/// Placed on an entity guarded by a stand. Incoming damage is taken by the stand instead.
/// </summary>
[RegisterComponent]
public sealed partial class StandGuardedComponent : Component
{
    public EntityUid Stand;
}
