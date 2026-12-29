using Robust.Shared.Serialization;

namespace Content.Shared.RobustOS;

/// <summary>
/// UI key used by the unified SpaceOS / Nanotrasen OS window on both PCs and PDAs.
/// </summary>
[Serializable, NetSerializable]
public enum RobustOsUiKey : byte
{
    Key
}

[Serializable, NetSerializable]
public enum RobustOsTerminalUiKey : byte
{
    Key
}

[Serializable, NetSerializable]
public enum RobustOsTerminalKind : byte
{
    Atm,
    FineTerminal
}

[Serializable, NetSerializable]
public enum RobustOsTerminalAction : byte
{
    Withdraw,
    PayOption
}

[Serializable, NetSerializable]
public enum RobustOsStage : byte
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
public enum RobustOsAction : byte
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
public sealed class RobustOsGameInfo
{
    public string Id = string.Empty;
    public string Title = string.Empty;
    public string Description = string.Empty;
    public string Tag = string.Empty;
    public int Price;
    public bool Owned;
}

[Serializable, NetSerializable]
public sealed class RobustOsUserInfo
{
    public string Id = string.Empty;
    public string Nick = string.Empty;
    public string Job = string.Empty;
    public string Device = string.Empty;
}

[Serializable, NetSerializable]
public sealed class RobustOsChatLine
{
    public string Nick = string.Empty;
    public string Job = string.Empty;
    public string Device = string.Empty;
    public string Text = string.Empty;
    public string Time = string.Empty;
}

[Serializable, NetSerializable]
public sealed class RobustOsDirectLine
{
    public string FromId = string.Empty;
    public string FromNick = string.Empty;
    public string ToId = string.Empty;
    public string ToNick = string.Empty;
    public string Text = string.Empty;
    public string Time = string.Empty;
}

[Serializable, NetSerializable]
public sealed class RobustOsCommentInfo
{
    public string AuthorNick = string.Empty;
    public string Text = string.Empty;
    public string Time = string.Empty;
}

[Serializable, NetSerializable]
public sealed class RobustOsPostInfo
{
    public int Id;
    public string AuthorId = string.Empty;
    public string AuthorNick = string.Empty;
    public string Title = string.Empty;
    public string Text = string.Empty;
    public string Time = string.Empty;
    public int Upvotes;
    public bool Voted;
    public List<RobustOsCommentInfo> Comments = new();
}

[Serializable, NetSerializable]
public sealed class RobustOsScoreInfo
{
    public string Nick = string.Empty;
    public int Value;
}

[Serializable, NetSerializable]
public sealed class RobustOsSs15State
{
    public bool Running;
    public int Rounds;
    public string Log = string.Empty;
}

/// <summary>
/// An AI car shown in the Robust#OS vehicle app. Binding is runtime-only and never persists.
/// </summary>
[Serializable, NetSerializable]
public sealed class RobustOsVehicleInfo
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
public sealed class RobustOsMarketItemInfo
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
public sealed class RobustOsDeliveryInfo
{
    public string ItemName = string.Empty;
    public string BuyerName = string.Empty;
    public string Status = string.Empty;
}

/// <summary>
/// Single state for the whole OS window (desktop, store, messenger, forum, mini-games).
/// </summary>
[Serializable, NetSerializable]
public sealed class RobustOsUiState : BoundUserInterfaceState
{
    public RobustOsStage Stage;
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
    public RobustOsSs15State Ss15 = new();
    public List<RobustOsGameInfo> Store = new();
    public List<string> Library = new();
    public List<RobustOsUserInfo> OnlineUsers = new();
    public List<RobustOsChatLine> RoundChat = new();
    public List<RobustOsDirectLine> DirectMessages = new();
    public List<RobustOsPostInfo> Posts = new();
    public List<RobustOsScoreInfo> ClickerScores = new();
    public List<RobustOsScoreInfo> MinesweeperScores = new();
    public List<RobustOsScoreInfo> Ss15Scores = new();
    public List<RobustOsScoreInfo> CoinScores = new();
    public List<RobustOsScoreInfo> GuessScores = new();
    public List<RobustOsVehicleInfo> Vehicles = new();
    public List<RobustOsMarketItemInfo> Market = new();
    public List<RobustOsDeliveryInfo> Deliveries = new();
}

[Serializable, NetSerializable]
public sealed class RobustOsTerminalOptionInfo
{
    public string Id = string.Empty;
    public string Name = string.Empty;
    public string Description = string.Empty;
    public int Price;
}

[Serializable, NetSerializable]
public sealed class RobustOsTerminalState : BoundUserInterfaceState
{
    public RobustOsTerminalKind Kind;
    public string Title = string.Empty;
    public string Notice = string.Empty;
    public string DepartmentName = string.Empty;
    public string CardName = string.Empty;
    public int Balance;
    public int Pending;
    public int DepartmentBalance;
    public bool HasCard;
    public bool AccessDenied;
    public List<RobustOsTerminalOptionInfo> Options = new();
}

[Serializable, NetSerializable]
public sealed class RobustOsTerminalMessage : BoundUserInterfaceMessage
{
    public RobustOsTerminalAction Action;
    public string Argument = string.Empty;
    public string Text = string.Empty;
    public int Value;

    public RobustOsTerminalMessage()
    {
    }

    public RobustOsTerminalMessage(RobustOsTerminalAction action, string argument = "", string text = "", int value = 0)
    {
        Action = action;
        Argument = argument;
        Text = text;
        Value = value;
    }
}

[Serializable, NetSerializable]
public sealed class RobustOsUiMessage : BoundUserInterfaceMessage
{
    public RobustOsAction Action;
    public string Argument = string.Empty;
    public string Text = string.Empty;
    public int Value;

    public RobustOsUiMessage()
    {
    }

    public RobustOsUiMessage(RobustOsAction action, string argument = "", string text = "", int value = 0)
    {
        Action = action;
        Argument = argument;
        Text = text;
        Value = value;
    }
}
