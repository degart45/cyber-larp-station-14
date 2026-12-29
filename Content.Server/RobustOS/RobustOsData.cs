namespace Content.Server.RobustOS;

/// <summary>
/// Persistent data root stored as JSON in user data.
/// </summary>
public sealed class RobustOsDatabase
{
    public Dictionary<string, RobustOsAccount> Accounts { get; set; } = new();
    public Dictionary<string, RobustOsPendingCharSettings> PendingCharacterSettings { get; set; } = new();
    public List<RobustOsPostData> Posts { get; set; } = new();
    public List<RobustOsDirectData> DirectMessages { get; set; } = new();
    public int NextPostId { get; set; } = 1;
}

public sealed class RobustOsAccount
{
    public string AccountId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    /// <summary>Name of the character the account was created for.</summary>
    public string CharacterName { get; set; } = string.Empty;
    /// <summary>Account that lives only for the current round.</summary>
    public bool RoundOnly { get; set; }
    public string Nickname { get; set; } = string.Empty;
    public bool CustomNickname { get; set; }
    public string? BiometricHash { get; set; }
    public string Theme { get; set; } = "classic";
    public List<string> OwnedGames { get; set; } = new();
    public int Money { get; set; }
    public int Ss15Rounds { get; set; }
    public int MinesweeperBest { get; set; }
    public int ClickerBest { get; set; }
    public int CoinBest { get; set; }
    public int GuessBest { get; set; }
    public string? Pin { get; set; }
}

public sealed class RobustOsPendingCharSettings
{
    public string Nickname { get; set; } = string.Empty;
    public string? Pin { get; set; }
}

public sealed class RobustOsPostData
{
    public int Id { get; set; }
    public string AuthorId { get; set; } = string.Empty;
    public string AuthorNick { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public string Time { get; set; } = string.Empty;
    public List<string> UpvotedBy { get; set; } = new();
    public List<RobustOsCommentData> Comments { get; set; } = new();
}

public sealed class RobustOsCommentData
{
    public string AuthorId { get; set; } = string.Empty;
    public string AuthorNick { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public string Time { get; set; } = string.Empty;
}

public sealed class RobustOsDirectData
{
    public string FromId { get; set; } = string.Empty;
    public string FromNick { get; set; } = string.Empty;
    public string ToId { get; set; } = string.Empty;
    public string ToNick { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public string Time { get; set; } = string.Empty;
}
