using System.Numerics;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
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

    [DataField]
    [ViewVariables]
    public string Department = string.Empty;
}

/// <summary>
/// Runtime binding state of a PDA to a character SpaceOS account.
/// </summary>
[RegisterComponent]
public sealed partial class StationOsPdaComponent : Component
{
    [ViewVariables]
    public string? BoundAccountId;

    [ViewVariables]
    public EntityUid? Viewer;

    [ViewVariables]
    public string Notice = string.Empty;
}

/// <summary>
/// Binds an ID card to a SpaceOS account. An account on a character card persists
/// between rounds, while a round-only account is removed on round restart.
/// </summary>
[RegisterComponent]
public sealed partial class StationOsCardAccountComponent : Component
{
    [ViewVariables]
    public string AccountId = string.Empty;

    [ViewVariables]
    public bool RoundOnly;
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

/// <summary>
/// An ATM that accepts cash. The inserted money is credited to the StationOS account
/// after the player says "перевести".
/// </summary>
[RegisterComponent]
public sealed partial class StationOsAtmComponent : Component
{
    [DataField]
    [ViewVariables]
    public string Department = string.Empty;

    [ViewVariables]
    public Dictionary<NetUserId, int> Pending = new();
}

/// <summary>
/// A terminal that accepts fines and service payments. The money goes to the Security department budget.
/// </summary>
[RegisterComponent]
public sealed partial class StationOsFineTerminalComponent : Component
{
}

/// <summary>
/// A marketplace delivery drone that flies from space to the order target.
/// Runtime only.
/// </summary>
[RegisterComponent]
public sealed partial class StationOsDeliveryDroneComponent : Component
{
    [ViewVariables]
    public NetUserId BuyerId;

    [ViewVariables]
    public string BuyerName = string.Empty;

    [ViewVariables]
    public string ItemProto = string.Empty;

    [ViewVariables]
    public string ItemName = string.Empty;

    [ViewVariables]
    public EntityUid DropAnchor;

    [ViewVariables]
    public MapId TargetMap;

    [ViewVariables]
    public Vector2 TargetPosition;

    [ViewVariables]
    public float Speed = 16f;
}

/// <summary>
/// A delivered parcel that can be opened only with the ID card of the buyer name.
/// </summary>
[RegisterComponent]
public sealed partial class StationOsDeliveryParcelComponent : Component
{
    [ViewVariables]
    public NetUserId OwnerId;

    [ViewVariables]
    public string OwnerName = string.Empty;

    [ViewVariables]
    public string ItemName = string.Empty;

    [ViewVariables]
    public List<string> Items = new();
}
