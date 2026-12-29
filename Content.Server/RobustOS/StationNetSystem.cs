using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Content.Shared.GameTicking;
using Content.Shared.RobustOS;
using Robust.Shared.ContentPack;
using Robust.Shared.Network;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server.RobustOS;

/// <summary>
/// Global persistent service for SpaceOS: accounts, StationSteam library, forum,
/// direct messages, binding codes, leaderboards and the round chat.
/// </summary>
public sealed partial class StationNetSystem : EntitySystem
{
    [Dependency] private IResourceManager _resources = default!;
    [Dependency] private IRobustRandom _random = default!;

    public const string GameSs15 = "ss15";
    public const string GameMinesweeper = "minesweeper";
    public const string GameClicker = "clicker";
    public const string GameCoin = "coin";
    public const string GameGuess = "guess";
    public const string SecurityDepartment = "Security";

    public static readonly string[] Themes = { "classic", "nt", "dark" };

    private static readonly ResPath DbPath = new("/robustos.json");
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        IncludeFields = true
    };

    private sealed class BindingEntry
    {
        public string UserId = string.Empty;
        public DateTime Expires;
    }

    private sealed class RoundChatEntry
    {
        public string Nick = string.Empty;
        public string Job = string.Empty;
        public string Device = string.Empty;
        public string Text = string.Empty;
        public string Time = string.Empty;
    }

    private RobustOsDatabase _db = new();
    private readonly Dictionary<string, BindingEntry> _bindingCodes = new();
    private readonly List<RoundChatEntry> _roundChat = new();
    private readonly Dictionary<string, RobustOsSs15State> _ss15Runs = new();
    private readonly Dictionary<string, int> _coinStreaks = new();
    private readonly Dictionary<string, GuessRun> _guessRuns = new();
    private readonly Dictionary<string, int> _departmentBudgets = new();

    private sealed class GuessRun
    {
        public int Secret;
        public int Tries;
    }

    public override void Initialize()
    {
        base.Initialize();

        Load();
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestartCleanup);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        Save();
    }

    #region Persistence

    private void Load()
    {
        try
        {
            if (!_resources.UserData.Exists(DbPath))
                return;

            var json = _resources.UserData.ReadAllText(DbPath);
            var loaded = JsonSerializer.Deserialize<RobustOsDatabase>(json, JsonOptions);
            if (loaded != null)
                _db = loaded;
        }
        catch (Exception e)
        {
            Log.Error($"Failed to load RobustOS database: {e}");
            _db = new RobustOsDatabase();
        }

        _db.Accounts ??= new Dictionary<string, RobustOsAccount>();
        _db.PendingCharacterSettings ??= new Dictionary<string, RobustOsPendingCharSettings>();
        // Round-only accounts never survive a restart.
        foreach (var accountId in _db.Accounts.Where(p => p.Value.RoundOnly).Select(p => p.Key).ToList())
            _db.Accounts.Remove(accountId);
        _db.Posts ??= new List<RobustOsPostData>();
        _db.DirectMessages ??= new List<RobustOsDirectData>();
        if (_db.NextPostId < 1)
            _db.NextPostId = 1;
    }

    public void Save()
    {
        try
        {
            var json = JsonSerializer.Serialize(_db, JsonOptions);
            _resources.UserData.WriteAllText(DbPath, json);
        }
        catch (Exception e)
        {
            Log.Error($"Failed to save RobustOS database: {e}");
        }
    }

    private void OnRoundRestartCleanup(RoundRestartCleanupEvent ev)
    {
        _roundChat.Clear();
        _bindingCodes.Clear();
        _ss15Runs.Clear();
        _coinStreaks.Clear();
        _guessRuns.Clear();
        _departmentBudgets.Clear();

        // Round-only accounts are deleted; character credits and salaries persist between rounds.
        foreach (var accountId in _db.Accounts.Where(p => p.Value.RoundOnly).Select(p => p.Key).ToList())
            _db.Accounts.Remove(accountId);

        Save();
    }

    public void AddDepartmentBalance(string department, int amount)
    {
        if (amount == 0)
            return;
        _departmentBudgets.TryGetValue(department, out var current);
        _departmentBudgets[department] = current + amount;
        Save();
    }

    public int GetDepartmentBalance(string department)
    {
        return _departmentBudgets.TryGetValue(department, out var value) ? value : 0;
    }

    #endregion

    #region Accounts

    public static string HashFingerprint(string fingerprint)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(fingerprint));
        return Convert.ToHexString(hash);
    }

    public bool TryGetAccount(string accountId, out RobustOsAccount account)
    {
        return _db.Accounts.TryGetValue(accountId, out account!);
    }

    public RobustOsAccount GetOrCreateAccount(string accountId, string ownerId = "")
    {
        if (_db.Accounts.TryGetValue(accountId, out var account))
            return account;

        account = new RobustOsAccount { AccountId = accountId, UserId = ownerId };
        _db.Accounts[accountId] = account;
        Save();
        return account;
    }

    /// <summary>
    /// Returns the persistent account of a character. A legacy account keyed by the player id
    /// is moved to the first character account so old credits are not lost.
    /// </summary>
    public RobustOsAccount GetOrCreateCharacterAccount(string accountId, NetUserId owner, string nickname)
    {
        if (!_db.Accounts.ContainsKey(accountId) &&
            _db.Accounts.TryGetValue(owner.ToString(), out var legacy) &&
            !legacy.RoundOnly)
        {
            _db.Accounts.Remove(owner.ToString());
            legacy.AccountId = accountId;
            _db.Accounts[accountId] = legacy;
        }

        var account = GetOrCreateAccount(accountId, owner.ToString());
        if (string.IsNullOrWhiteSpace(account.CharacterName) && !string.IsNullOrWhiteSpace(nickname))
            account.CharacterName = nickname.Trim();
        SetAccountNickname(account, nickname);
        Save();
        return account;
    }

    /// <summary>
    /// Creates an account that lives only for the current round. It is removed on round restart.
    /// </summary>
    public RobustOsAccount CreateRoundAccount(NetUserId owner, string nickname)
    {
        var accountId = $"round:{Guid.NewGuid():N}";
        var account = new RobustOsAccount
        {
            AccountId = accountId,
            UserId = owner.ToString(),
            RoundOnly = true,
            CharacterName = nickname.Trim(),
            Nickname = nickname.Trim()
        };
        _db.Accounts[accountId] = account;
        Save();
        return account;
    }

    public void SetAccountNickname(RobustOsAccount account, string nickname)
    {
        // A nickname chosen by the player is unique and must not be overwritten by the character name.
        if (account.CustomNickname)
            return;

        if (string.IsNullOrWhiteSpace(nickname) || account.Nickname == nickname)
            return;

        account.Nickname = nickname.Trim();
        Save();
    }

    /// <summary>
    /// Sets a unique nickname chosen by the player. Nicknames are compared case-insensitively.
    /// </summary>
    public bool TrySetNickname(RobustOsAccount account, string nickname, out string error)
    {
        error = string.Empty;
        nickname = nickname.Trim();

        if (nickname.Length < 2 || nickname.Length > 16)
        {
            error = "Никнейм должен быть от 2 до 16 символов.";
            return false;
        }

        foreach (var c in nickname)
        {
            if (!char.IsLetterOrDigit(c) && c != '_' && c != '-')
            {
                error = "В никнейме допустимы только буквы, цифры, _ и -.";
                return false;
            }
        }

        foreach (var pair in _db.Accounts)
        {
            if (ReferenceEquals(pair.Value, account))
                continue;

            if (string.Equals(pair.Value.Nickname, nickname, StringComparison.OrdinalIgnoreCase))
            {
                error = "Этот никнейм уже занят. Выберите другой.";
                return false;
            }
        }

        account.Nickname = nickname;
        account.CustomNickname = true;
        Save();
        error = "Никнейм сохранён.";
        return true;
    }

    private static string PendingKey(NetUserId userId, string characterName)
    {
        return $"{userId}:{(characterName ?? string.Empty).Trim().ToLowerInvariant()}";
    }

    public (string Nickname, bool PinSet) GetPendingCharacterSettings(NetUserId userId, string characterName)
    {
        if (string.IsNullOrWhiteSpace(characterName))
            return (string.Empty, false);

        if (!_db.PendingCharacterSettings.TryGetValue(PendingKey(userId, characterName), out var pending))
            return (string.Empty, false);

        return (pending.Nickname ?? string.Empty, !string.IsNullOrEmpty(pending.Pin));
    }

    public bool TrySetPendingCharacterNickname(NetUserId userId, string characterName, string nickname, out string error)
    {
        error = string.Empty;
        nickname = (nickname ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(characterName))
        {
            error = "Имя персонажа не указано.";
            return false;
        }

        if (nickname.Length > 0)
        {
            if (nickname.Length < 2 || nickname.Length > 16)
            {
                error = "Никнейм должен быть от 2 до 16 символов.";
                return false;
            }

            foreach (var c in nickname)
            {
                if (!char.IsLetterOrDigit(c) && c != '_' && c != '-')
                {
                    error = "В никнейме допустимы только буквы, цифры, _ и -.";
                    return false;
                }
            }

            foreach (var pair in _db.Accounts)
            {
                if (string.Equals(pair.Value.Nickname, nickname, StringComparison.OrdinalIgnoreCase))
                {
                    error = "Этот никнейм уже занят. Выберите другой.";
                    return false;
                }
            }
        }

        var key = PendingKey(userId, characterName);
        if (!_db.PendingCharacterSettings.TryGetValue(key, out var pending))
        {
            pending = new RobustOsPendingCharSettings();
            _db.PendingCharacterSettings[key] = pending;
        }

        pending.Nickname = nickname;
        Save();
        error = nickname.Length == 0 ? "Никнейм сброшен." : "Никнейм сохранён.";
        return true;
    }

    public bool TrySetPendingCharacterPin(NetUserId userId, string characterName, string pin, out string error)
    {
        error = string.Empty;
        if (!StationNetSystem.TryValidatePin(pin, out error))
            return false;

        if (string.IsNullOrWhiteSpace(characterName))
        {
            error = "Имя персонажа не указано.";
            return false;
        }

        var key = PendingKey(userId, characterName);
        if (!_db.PendingCharacterSettings.TryGetValue(key, out var pending))
        {
            pending = new RobustOsPendingCharSettings();
            _db.PendingCharacterSettings[key] = pending;
        }

        pending.Pin = pin.Trim();
        Save();
        error = "PIN-код сохранён.";
        return true;
    }

    public void ApplyPendingCharacterSettings(RobustOsAccount account, NetUserId userId, string characterName)
    {
        if (string.IsNullOrWhiteSpace(characterName))
            return;

        if (!_db.PendingCharacterSettings.TryGetValue(PendingKey(userId, characterName), out var pending))
            return;

        if (!string.IsNullOrWhiteSpace(pending.Nickname) && !account.CustomNickname)
            TrySetNickname(account, pending.Nickname, out _);

        if (!string.IsNullOrEmpty(pending.Pin) && string.IsNullOrEmpty(account.Pin))
            SetPin(account, pending.Pin, out _);
    }

    #endregion

    #region Binding codes

    public string GenerateBindingCode(NetUserId userId)
    {
        var uid = userId.ToString();
        RemoveExpiredCodes();

        foreach (var pair in _bindingCodes.Where(p => p.Value.UserId == uid).ToList())
            _bindingCodes.Remove(pair.Key);

        string code;
        do
        {
            code = _random.Next(100000, 1000000).ToString();
        } while (_bindingCodes.ContainsKey(code));

        _bindingCodes[code] = new BindingEntry
        {
            UserId = uid,
            Expires = DateTime.UtcNow.AddMinutes(10)
        };
        return code;
    }

    public string GetBindingCode(NetUserId userId)
    {
        var uid = userId.ToString();
        RemoveExpiredCodes();
        foreach (var pair in _bindingCodes)
        {
            if (pair.Value.UserId == uid)
                return pair.Key;
        }

        return string.Empty;
    }

    public bool TryRedeemBindingCode(string code, NetUserId userId)
    {
        code = code.Trim();
        if (code.Length == 0)
            return false;

        RemoveExpiredCodes();
        if (!_bindingCodes.TryGetValue(code, out var entry))
            return false;

        if (entry.UserId != userId.ToString())
            return false;

        _bindingCodes.Remove(code);
        return true;
    }

    private void RemoveExpiredCodes()
    {
        var now = DateTime.UtcNow;
        foreach (var pair in _bindingCodes.Where(p => p.Value.Expires < now).ToList())
            _bindingCodes.Remove(pair.Key);
    }

    #endregion

    #region Store and library

    public List<RobustOsGameInfo> GetStore(RobustOsAccount account)
    {
        return new List<RobustOsGameInfo>
        {
            new()
            {
                Id = GameSs15,
                Title = "Space Station 15",
                Tag = "Хит продаж / Ранний доступ",
                Description = "Симулятор выживания на станции. Чини сингулярность, воруй диски капитана и не поскользнись на банане.",
                Price = 799,
                Owned = account.OwnedGames.Contains(GameSs15)
            },
            new()
            {
                Id = GameMinesweeper,
                Title = "Сапёр",
                Tag = "Классика",
                Description = "Классический сапёр. Таблица рекордов по времени.",
                Price = 199,
                Owned = account.OwnedGames.Contains(GameMinesweeper)
            },
            new()
            {
                Id = GameClicker,
                Title = "Кликер клоуна",
                Tag = "Аркада",
                Description = "Жми по клоуну и бей глобальный рекорд. HONK!",
                Price = 299,
                Owned = account.OwnedGames.Contains(GameClicker)
            },
            new()
            {
                Id = GameCoin,
                Title = "Орёл или решка",
                Tag = "Азарт",
                Description = "Угадай сторону монеты и набей серию побед. Рекорд — самая длинная серия.",
                Price = 149,
                Owned = account.OwnedGames.Contains(GameCoin)
            },
            new()
            {
                Id = GameGuess,
                Title = "Угадай число",
                Tag = "Логика",
                Description = "Сервер загадал число от 1 до 100. Угадай его за меньшее число попыток.",
                Price = 249,
                Owned = account.OwnedGames.Contains(GameGuess)
            }
        };
    }

    public bool IsOwned(RobustOsAccount account, string gameId)
    {
        return account.OwnedGames.Contains(gameId);
    }

    public bool BuyGame(RobustOsAccount account, string gameId, out string error)
    {
        error = string.Empty;
        if (account.OwnedGames.Contains(gameId))
        {
            error = "Игра уже в библиотеке.";
            return false;
        }

        var game = GetStore(account).FirstOrDefault(g => g.Id == gameId);
        if (game == null)
        {
            error = "Игра не найдена в магазине.";
            return false;
        }

        if (account.Money < game.Price)
        {
            error = $"Недостаточно кредитов. Нужно {game.Price}, есть {account.Money}.";
            return false;
        }

        account.Money -= game.Price;
        account.OwnedGames.Add(gameId);
        Save();
        error = game.Price == 0 ? "Игра добавлена в библиотеку." : "Покупка совершена.";
        return true;
    }

    #endregion

    #region Bank

    public static bool TryValidatePin(string pin, out string error)
    {
        error = string.Empty;
        pin = pin.Trim();
        if (pin.Length != 4 || pin.Any(c => !char.IsDigit(c)))
        {
            error = "PIN-код должен состоять из 4 цифр.";
            return false;
        }

        return true;
    }

    public bool SetPin(RobustOsAccount account, string pin, out string error)
    {
        if (!string.IsNullOrEmpty(account.Pin))
        {
            error = "PIN-код уже задан. Изменить его нельзя.";
            return false;
        }

        pin = pin.Trim();
        if (!TryValidatePin(pin, out error))
            return false;

        account.Pin = pin;
        Save();
        error = "PIN-код сохранён.";
        return true;
    }

    public bool VerifyPin(RobustOsAccount account, string pin)
    {
        return !string.IsNullOrEmpty(account.Pin) && account.Pin == pin.Trim();
    }

    public bool TransferMoney(string fromAccountId, string toNickname, int amount, out string error)
    {
        error = string.Empty;
        if (amount <= 0)
        {
            error = "Сумма перевода должна быть больше нуля.";
            return false;
        }

        var fromAccount = GetOrCreateAccount(fromAccountId);
        if (fromAccount.Money < amount)
        {
            error = $"Недостаточно кредитов. Есть {fromAccount.Money}.";
            return false;
        }

        toNickname = toNickname.Trim();
        RobustOsAccount? toAccount = null;
        foreach (var pair in _db.Accounts)
        {
            if (pair.Key == fromAccountId)
                continue;
            if (string.Equals(pair.Value.Nickname, toNickname, StringComparison.OrdinalIgnoreCase))
            {
                toAccount = pair.Value;
                break;
            }
        }

        if (toAccount == null)
        {
            error = "Получатель с таким никнеймом не найден.";
            return false;
        }

        fromAccount.Money -= amount;
        toAccount.Money += amount;
        Save();
        error = $"Переведено {amount} кр. игроку {toAccount.Nickname}.";
        return true;
    }

    public static int SalaryForJob(string jobProto)
    {
        return jobProto switch
        {
            "Captain" => 300,
            "HeadOfPersonnel" or "ChiefEngineer" or "ChiefMedicalOfficer" or "ResearchDirector" or "HeadOfSecurity" => 250,
            "Quartermaster" or "Warden" => 200,
            "SecurityOfficer" or "Detective" or "SecurityCadet" or "Brigmedic" => 180,
            "StationEngineer" or "AtmosphericTechnician" or "MedicalDoctor" or "Chemist" or "Scientist" or "Paramedic" or "Roboticist" or "CargoTechnician" or "SalvageSpecialist" => 110,
            _ => 100
        };
    }

    #endregion

    #region Round chat and direct messages

    public void AddMoney(RobustOsAccount account, int amount)
    {
        account.Money += amount;
        Save();
    }

    public void SendRoundChat(string nick, string job, string device, string text)
    {
        text = text.Trim();
        if (text.Length == 0)
            return;
        if (text.Length > 300)
            text = text[..300];

        _roundChat.Add(new RoundChatEntry
        {
            Nick = nick,
            Job = job,
            Device = device,
            Text = text,
            Time = DateTime.Now.ToString("HH:mm")
        });

        if (_roundChat.Count > 100)
            _roundChat.RemoveAt(0);
    }

    public List<RobustOsChatLine> GetRoundChat()
    {
        return _roundChat.Select(l => new RobustOsChatLine
        {
            Nick = l.Nick,
            Job = l.Job,
            Device = l.Device,
            Text = l.Text,
            Time = l.Time
        }).ToList();
    }

    public bool SendDirect(NetUserId from, NetUserId to, string fromNick, string toNick, string text, out string error)
    {
        error = string.Empty;
        text = text.Trim();
        if (text.Length == 0)
        {
            error = "Пустое сообщение.";
            return false;
        }

        if (from == to)
        {
            error = "Нельзя отправить сообщение самому себе.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(fromNick))
            fromNick = from.ToString();
        if (string.IsNullOrWhiteSpace(toNick))
            toNick = to.ToString();

        if (text.Length > 300)
            text = text[..300];

        _db.DirectMessages.Add(new RobustOsDirectData
        {
            FromId = from.ToString(),
            FromNick = fromNick,
            ToId = to.ToString(),
            ToNick = toNick,
            Text = text,
            Time = DateTime.Now.ToString("dd.MM HH:mm")
        });

        if (_db.DirectMessages.Count > 1000)
            _db.DirectMessages.RemoveAt(0);

        Save();
        return true;
    }

    public List<RobustOsDirectLine> GetDirectMessages(NetUserId userId)
    {
        var uid = userId.ToString();
        return _db.DirectMessages
            .Where(m => m.FromId == uid || m.ToId == uid)
            .Select(m => new RobustOsDirectLine
            {
                FromId = m.FromId,
                FromNick = m.FromNick,
                ToId = m.ToId,
                ToNick = m.ToNick,
                Text = m.Text,
                Time = m.Time
            }).ToList();
    }

    #endregion

    #region RediStation forum

    public List<RobustOsPostInfo> GetPosts(NetUserId viewerId)
    {
        var uid = viewerId.ToString();
        return _db.Posts
            .OrderByDescending(p => p.Id)
            .Select(p => new RobustOsPostInfo
            {
                Id = p.Id,
                AuthorId = p.AuthorId,
                AuthorNick = p.AuthorNick,
                Title = p.Title,
                Text = p.Text,
                Time = p.Time,
                Upvotes = p.UpvotedBy.Count,
                Voted = p.UpvotedBy.Contains(uid),
                Comments = p.Comments.Select(c => new RobustOsCommentInfo
                {
                    AuthorNick = c.AuthorNick,
                    Text = c.Text,
                    Time = c.Time
                }).ToList()
            }).ToList();
    }

    public bool CreatePost(NetUserId author, string authorNick, string title, string text, out string error)
    {
        error = string.Empty;
        title = title.Trim();
        text = text.Trim();

        if (title.Length == 0 || text.Length == 0)
        {
            error = "Нужны заголовок и текст поста.";
            return false;
        }

        if (title.Length > 80)
            title = title[..80];
        if (text.Length > 2000)
            text = text[..2000];

        if (string.IsNullOrWhiteSpace(authorNick))
            authorNick = author.ToString();

        _db.Posts.Add(new RobustOsPostData
        {
            Id = _db.NextPostId++,
            AuthorId = author.ToString(),
            AuthorNick = authorNick,
            Title = title,
            Text = text,
            Time = DateTime.Now.ToString("dd.MM HH:mm")
        });

        Save();
        return true;
    }

    public bool AddComment(NetUserId author, string authorNick, int postId, string text, out string error)
    {
        error = string.Empty;
        text = text.Trim();

        if (text.Length == 0)
        {
            error = "Пустой комментарий.";
            return false;
        }

        var post = _db.Posts.FirstOrDefault(p => p.Id == postId);
        if (post == null)
        {
            error = "Пост не найден.";
            return false;
        }

        if (text.Length > 500)
            text = text[..500];

        if (string.IsNullOrWhiteSpace(authorNick))
            authorNick = author.ToString();

        post.Comments.Add(new RobustOsCommentData
        {
            AuthorId = author.ToString(),
            AuthorNick = authorNick,
            Text = text,
            Time = DateTime.Now.ToString("dd.MM HH:mm")
        });

        Save();
        return true;
    }

    public void ToggleUpvote(NetUserId userId, int postId)
    {
        var post = _db.Posts.FirstOrDefault(p => p.Id == postId);
        if (post == null)
            return;

        var uid = userId.ToString();
        if (!post.UpvotedBy.Remove(uid))
            post.UpvotedBy.Add(uid);

        Save();
    }

    #endregion

    #region Mini-games

    public RobustOsSs15State GetSs15State(string accountId)
    {
        if (!_ss15Runs.TryGetValue(accountId, out var run))
            return new RobustOsSs15State();

        return CloneSs15(run);
    }

    private static RobustOsSs15State CloneSs15(RobustOsSs15State run)
    {
        return new RobustOsSs15State
        {
            Running = run.Running,
            Rounds = run.Rounds,
            Log = run.Log
        };
    }

    public RobustOsSs15State ApplySs15Action(string accountId, string action)
    {
        if (!_ss15Runs.TryGetValue(accountId, out var run))
        {
            run = new RobustOsSs15State();
            _ss15Runs[accountId] = run;
        }

        if (!run.Running)
        {
            run.Running = true;
            run.Rounds = 0;
            run.Log = string.Empty;
        }

        var roll = _random.Next(100);
        bool survived;
        string line;

        switch (action)
        {
            case "repair":
                survived = roll < 60;
                line = survived
                    ? "Вы затянули сингулярность скотчем. Раунд выжил."
                    : "Сингулярность съела инженерный отсек.";
                break;
            case "steal":
                survived = roll < 45;
                line = survived
                    ? "Диски капитана в кармане. Никто не заметил."
                    : "Капитан вызвал шаттл и сдал вас СБ.";
                break;
            case "banana":
                survived = roll < 55;
                line = survived
                    ? "Вы поскользнулись на банане. Клоун аплодирует, раунд выжил."
                    : "Банановая кожура отправила вас в космос.";
                break;
            default:
                return CloneSs15(run);
        }

        var account = GetOrCreateAccount(accountId);
        if (survived)
        {
            run.Rounds++;
            if (run.Rounds > account.Ss15Rounds)
                account.Ss15Rounds = run.Rounds;
        }
        else
        {
            run.Running = false;
            line += $" Пережито раундов: {run.Rounds}.";
        }

        run.Log = string.IsNullOrEmpty(run.Log) ? line : $"{line}\n{run.Log}";
        if (run.Log.Length > 900)
            run.Log = run.Log[..900];

        Save();
        return CloneSs15(run);
    }

    public bool SubmitMinesweeper(string accountId, int seconds)
    {
        if (seconds < 3 || seconds > 3600)
            return false;

        var account = GetOrCreateAccount(accountId);
        if (account.MinesweeperBest == 0 || seconds < account.MinesweeperBest)
        {
            account.MinesweeperBest = seconds;
            Save();
        }

        return true;
    }

    public bool SubmitCoin(string accountId, bool heads, out bool win, out int streak)
    {
        win = _random.Next(2) == (heads ? 0 : 1);
        _coinStreaks.TryGetValue(accountId, out var current);
        current = win ? current + 1 : 0;
        _coinStreaks[accountId] = current;
        streak = current;

        var account = GetOrCreateAccount(accountId);
        if (current > account.CoinBest)
        {
            account.CoinBest = current;
            Save();
        }

        return win;
    }

    public int GetCoinStreak(string accountId)
    {
        return _coinStreaks.TryGetValue(accountId, out var streak) ? streak : 0;
    }

    public List<RobustOsScoreInfo> GetCoinScores()
    {
        return _db.Accounts.Values
            .Where(a => a.CoinBest > 0)
            .OrderByDescending(a => a.CoinBest)
            .Take(10)
            .Select(a => new RobustOsScoreInfo { Nick = a.Nickname, Value = a.CoinBest })
            .ToList();
    }

    public bool SubmitGuess(string accountId, int guess, out bool correct, out int tries, out string message)
    {
        correct = false;
        message = string.Empty;
        if (guess < 1 || guess > 100)
        {
            tries = 0;
            message = "Введите число от 1 до 100.";
            return false;
        }

        if (!_guessRuns.TryGetValue(accountId, out var run))
        {
            run = new GuessRun { Secret = _random.Next(1, 101) };
            _guessRuns[accountId] = run;
        }

        run.Tries++;
        tries = run.Tries;
        if (guess == run.Secret)
        {
            correct = true;
            var account = GetOrCreateAccount(accountId);
            if (account.GuessBest == 0 || run.Tries < account.GuessBest)
                account.GuessBest = run.Tries;
            Save();
            message = $"Верно! Число {run.Secret} угадано за {run.Tries} попыток. Загадано новое число.";
            _guessRuns.Remove(accountId);
            return true;
        }

        message = guess < run.Secret
            ? $"Попытка {run.Tries}: {guess} — больше."
            : $"Попытка {run.Tries}: {guess} — меньше.";
        return true;
    }

    public List<RobustOsScoreInfo> GetGuessScores()
    {
        return _db.Accounts.Values
            .Where(a => a.GuessBest > 0)
            .OrderBy(a => a.GuessBest)
            .Take(10)
            .Select(a => new RobustOsScoreInfo { Nick = a.Nickname, Value = a.GuessBest })
            .ToList();
    }

    public bool SubmitClicker(string accountId, int score)
    {
        if (score < 0 || score > 100000)
            return false;

        var account = GetOrCreateAccount(accountId);
        if (score > account.ClickerBest)
        {
            account.ClickerBest = score;
            Save();
        }

        return true;
    }

    public List<RobustOsScoreInfo> GetClickerScores()
    {
        return _db.Accounts.Values
            .Where(a => a.ClickerBest > 0)
            .OrderByDescending(a => a.ClickerBest)
            .Take(10)
            .Select(a => new RobustOsScoreInfo { Nick = a.Nickname, Value = a.ClickerBest })
            .ToList();
    }

    public List<RobustOsScoreInfo> GetMinesweeperScores()
    {
        return _db.Accounts.Values
            .Where(a => a.MinesweeperBest > 0)
            .OrderBy(a => a.MinesweeperBest)
            .Take(10)
            .Select(a => new RobustOsScoreInfo { Nick = a.Nickname, Value = a.MinesweeperBest })
            .ToList();
    }

    public List<RobustOsScoreInfo> GetSs15Scores()
    {
        return _db.Accounts.Values
            .Where(a => a.Ss15Rounds > 0)
            .OrderByDescending(a => a.Ss15Rounds)
            .Take(10)
            .Select(a => new RobustOsScoreInfo { Nick = a.Nickname, Value = a.Ss15Rounds })
            .ToList();
    }

    #endregion
}
