namespace Content.Server.Stands;

/// <summary>
/// Marks a sound cannon projectile that pushes the target on hit.
/// </summary>
[RegisterComponent]
public sealed partial class StandSoundProjectileComponent : Component
{
    [DataField]
    public float Knockback = 5f;
}
