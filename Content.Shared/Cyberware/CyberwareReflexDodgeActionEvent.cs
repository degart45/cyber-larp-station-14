using Content.Shared.Actions;

namespace Content.Shared.Cyberware;

/// <summary>
/// Raised when the reflex dodger button is pressed. It is an instant action that carries the
/// cursor point: one press dives toward the cursor, without a second left click.
/// </summary>
public sealed partial class CyberwareReflexDodgeActionEvent : CursorInstantActionEvent
{
}
