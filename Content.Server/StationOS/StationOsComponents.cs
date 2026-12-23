using Robust.Shared.GameObjects;
using Robust.Shared.Network;
using Robust.Shared.ViewVariables;

namespace Content.Server.StationOS;

/// <summary>
/// Marks a stationary computer as a SpaceOS terminal.
/// </summary>
[RegisterComponent]
public sealed partial class StationOsComputerComponent : Component
{
    [ViewVariables]
    public NetUserId? LoggedInUser;

    [ViewVariables]
    public EntityUid? Viewer;

    [ViewVariables]
    public string Notice = string.Empty;
}

/// <summary>
/// Runtime binding state of a PDA to a persistent SpaceOS account.
/// </summary>
[RegisterComponent]
public sealed partial class StationOsPdaComponent : Component
{
    [ViewVariables]
    public NetUserId? BoundUser;

    [ViewVariables]
    public EntityUid? Viewer;

    [ViewVariables]
    public string Notice = string.Empty;
}

/// <summary>
/// PDA cartridge program that launches the Robust#OS desktop window.
/// </summary>
[RegisterComponent]
public sealed partial class StationOsCartridgeComponent : Component
{
}

/// <summary>
/// AI car that can be bound to an ID card from the Robust#OS vehicle app.
/// The binding lives only in this component and is never saved to the JSON database.
/// </summary>
[RegisterComponent]
public sealed partial class StationOsAiCarComponent : Component
{
    [ViewVariables]
    public NetUserId? BoundUser;

    [ViewVariables]
    public string BoundCardName = string.Empty;

    [ViewVariables]
    public bool Active;
}
