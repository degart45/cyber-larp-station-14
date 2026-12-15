using Content.Shared.Actions;

namespace Content.Shared.Cyberware;

/// <summary>
/// Raised when the reflex dodger button is pressed. It is an instant action: one press makes
/// the side-step, without a second left click.
/// </summary>
public sealed partial class CyberwareReflexDodgeActionEvent : InstantActionEvent
{
}
