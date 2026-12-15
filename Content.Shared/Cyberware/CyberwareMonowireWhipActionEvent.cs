using Content.Shared.Actions;

namespace Content.Shared.Cyberware;

/// <summary>
/// Raised when the monowire whip button is pressed. One press lashes at the cursor point,
/// without a second left click.
/// </summary>
public sealed partial class CyberwareMonowireWhipActionEvent : CursorInstantActionEvent
{
}
