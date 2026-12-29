using Robust.Shared.Serialization;

namespace Content.Shared.StationOS;

/// <summary>
/// UI key used by the unified SpaceOS / Nanotrasen OS window on both PCs and PDAs.
/// </summary>
[Serializable, NetSerializable]
public enum StationOsUiKey : byte
{
    Key
}

[Serializable, NetSerializable]
public enum StationOsTerminalUiKey : byte
{
    Key
}

[Serializable, NetSerializable]
public enum StationOsTerminalKind : byte
{
    Atm,
    FineTerminal
}

[Serializable, NetSerializable]
public enum StationOsTerminalAction : byte
{
    Withdraw,
    PayOption
}

[Serializable, NetSerializable]
public enum StationOsStage : byte
{
    /// <summary>Stationary PC waiting for a fingerprint scan.</summary>
    Fingerprint,
    /// <summary>Unbound PDA waiting for an ID card to bind.</summary>
    BindCard,
    /// <summary>PDA is bound but an ID card must be inserted.</summary>
    NeedId,
    /// <summary>PDA is bound to another account.</summary>
    Locked,
    /// <summary>Logged in, desktop is available.</summary>
    Desktop
}

[Serializable, NetSerializable]
public enum StationOsAction : byte
{
    ScanFingerprint,
    UnbindPdas,
    SetTheme,
    Logout,
    Refresh,
    BuyGame,
    SendChat,
    SendDirect,
    CreatePost,
    AddComment,
    UpvotePost,
    Ss15Action,
    SubmitMinesweeper,
    SubmitClicker,
    BindVehicle,
    UnbindVehicle,
    ToggleVehicleAi,
    SetNickname,
    BuyMarketItem,
    SetPin,
    TransferMoney,
    SubmitCoin,
    SubmitGuess,
    UseCharacterAccount,
    CreateRoundAccount
}

[Serializable, NetSerializable]
public sealed class StationOsGameInfo
{
    public string Id = string.Empty;
    public string Title = string.Empty;
    public string Description = string.Empty;
    public string Tag = string.Empty;
    public int Price;
    public bool Owned;
}

[Serializable, NetSerializable]
public sealed class StationOsUserInfo
{
    public string Id = string.Empty;
    public string Nick = string.Empty;
    public string Job = string.Empty;
    public string Device = string.Empty;
}

[Serializable, NetSerializable]
public sealed class StationOsChatLine
{
    public string Nick = string.Empty;
    public string Job = string.Empty;
    public string Device = string.Empty;
    public string Text = string.Empty;
    public string Time = string.Empty;
}

[Serializable, NetSerializable]
public sealed class StationOsDirectLine
{
    public string FromId = string.Empty;
    public string FromNick = string.Empty;
    public string ToId = string.Empty;
    public string ToNick = string.Empty;
    public string Text = string.Empty;
    public string Time = string.Empty;
}

[Serializable, NetSerializable]
public sealed class StationOsCommentInfo
{
    public string AuthorNick = string.Empty;
    public string Text = string.Empty;
    public string Time = string.Empty;
}

[Serializable, NetSerializable]
public sealed class StationOsPostInfo
{
    public int Id;
    public string AuthorId = string.Empty;
    public string AuthorNick = string.Empty;
    public string Title = string.Empty;
    public string Text = string.Empty;
    public string Time = string.Empty;
    public int Upvotes;
    public bool Voted;
    public List<StationOsCommentInfo> Comments = new();
}

[Serializable, NetSerializable]
public sealed class StationOsScoreInfo
{
    public string Nick = string.Empty;
    public int Value;
}

[Serializable, NetSerializable]
public sealed class StationOsSs15State
{
    public bool Running;
    public int Rounds;
    public string Log = string.Empty;
}

/// <summary>
/// An AI car shown in the Robust#OS vehicle app. Binding is runtime-only and never persists.
/// </summary>
[Serializable, NetSerializable]
public sealed class StationOsVehicleInfo
{
    public string Id = string.Empty;
    public string Name = string.Empty;
    public bool Bound;
    public bool BoundToMe;
    public string BoundCardName = string.Empty;
    public bool Active;
}

/// <summary>
/// An item in the Robust#OS marketplace, delivered by a drone from space.
/// </summary>
[Serializable, NetSerializable]
public sealed class StationOsMarketItemInfo
{
    public string Id = string.Empty;
    public string Name = string.Empty;
    public string Description = string.Empty;
    public string Tag = string.Empty;
    public int Price;
}

/// <summary>
/// A marketplace order that is on its way by drone.
/// </summary>
[Serializable, NetSerializable]
public sealed class StationOsDeliveryInfo
{
    public string ItemName = string.Empty;
    public string BuyerName = string.Empty;
    public string Status = string.Empty;
}

/// <summary>
/// Single state for the whole OS window (desktop, store, messenger, forum, mini-games).
/// </summary>
[Serializable, NetSerializable]
public sealed class StationOsUiState : BoundUserInterfaceState
{
    public StationOsStage Stage;
    public bool IsPda;
    public string DeviceName = string.Empty;
    public string Notice = string.Empty;
    public string MyId = string.Empty;
    public string Nickname = string.Empty;
    public string Theme = "classic";
    public bool FingerprintBound;
    public int BoundPdaCount;
    public int Money;
    public string Clock = string.Empty;
    public int MySs15Rounds;
    public int MyMinesweeperBest;
    public int MyClickerBest;
    public int MyCoinBest;
    public int MyGuessBest;
    public int CoinStreak;
    public string CoinLog = string.Empty;
    public string GuessLog = string.Empty;
    public string JobTitle = string.Empty;
    public string DepartmentName = string.Empty;
    public bool PinSet;
    public bool HasIdCard;
    public bool NicknameCustom;
    public bool RoundAccount;
    public string IdCardName = string.Empty;
    public StationOsSs15State Ss15 = new();
    public List<StationOsGameInfo> Store = new();
    public List<string> Library = new();
    public List<StationOsUserInfo> OnlineUsers = new();
    public List<StationOsChatLine> RoundChat = new();
    public List<StationOsDirectLine> DirectMessages = new();
    public List<StationOsPostInfo> Posts = new();
    public List<StationOsScoreInfo> ClickerScores = new();
    public List<StationOsScoreInfo> MinesweeperScores = new();
    public List<StationOsScoreInfo> Ss15Scores = new();
    public List<StationOsScoreInfo> CoinScores = new();
    public List<StationOsScoreInfo> GuessScores = new();
    public List<StationOsVehicleInfo> Vehicles = new();
    public List<StationOsMarketItemInfo> Market = new();
    public List<StationOsDeliveryInfo> Deliveries = new();
}

[Serializable, NetSerializable]
public sealed class StationOsTerminalOptionInfo
{
    public string Id = string.Empty;
    public string Name = string.Empty;
    public string Description = string.Empty;
    public int Price;
}

[Serializable, NetSerializable]
public sealed class StationOsTerminalState : BoundUserInterfaceState
{
    public StationOsTerminalKind Kind;
    public string Title = string.Empty;
    public string Notice = string.Empty;
    public string DepartmentName = string.Empty;
    public string CardName = string.Empty;
    public int Balance;
    public int Pending;
    public int DepartmentBalance;
    public bool HasCard;
    public bool AccessDenied;
    public List<StationOsTerminalOptionInfo> Options = new();
}

[Serializable, NetSerializable]
public sealed class StationOsTerminalMessage : BoundUserInterfaceMessage
{
    public StationOsTerminalAction Action;
    public string Argument = string.Empty;
    public string Text = string.Empty;
    public int Value;

    public StationOsTerminalMessage()
    {
    }

    public StationOsTerminalMessage(StationOsTerminalAction action, string argument = "", string text = "", int value = 0)
    {
        Action = action;
        Argument = argument;
        Text = text;
        Value = value;
    }
}

[Serializable, NetSerializable]
public sealed class StationOsUiMessage : BoundUserInterfaceMessage
{
    public StationOsAction Action;
    public string Argument = string.Empty;
    public string Text = string.Empty;
    public int Value;

    public StationOsUiMessage()
    {
    }

    public StationOsUiMessage(StationOsAction action, string argument = "", string text = "", int value = 0)
    {
        Action = action;
        Argument = argument;
        Text = text;
        Value = value;
    }
}
