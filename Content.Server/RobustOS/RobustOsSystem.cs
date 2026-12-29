using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server.Access.Systems;
using Content.Server.Power.Components;
using Content.Shared.Access.Components;
using Content.Shared.Buckle.Components;
using Content.Shared.Forensics.Components;
using Content.Shared.GameTicking;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.PDA;
using Content.Shared.Popups;
using Content.Shared.Roles.Jobs;
using Content.Shared.RobustOS;
using Content.Shared.UserInterface;
using Content.Shared.Vehicle;
using Robust.Server.GameObjects;
using Robust.Server.Player;
using Robust.Shared.GameObjects;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server.RobustOS;

/// <summary>
/// Per-terminal SpaceOS logic: fingerprint login on PCs, ID card and binding checks on PDAs,
/// desktop actions, store, Quacker messenger, RediStation forum and mini-game records.
/// </summary>
public sealed partial class RobustOsSystem : EntitySystem
{
    [Dependency] private StationNetSystem _net = default!;
    [Dependency] private IServerNetManager _netManager = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private IdCardSystem _idCard = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private IGameTiming _timing = default!;

    private sealed class OnlineEntry
    {
        public NetUserId UserId;
        public EntityUid Terminal;
        public bool IsPda;
    }

    private readonly Dictionary<NetUserId, OnlineEntry> _online = new();
    private readonly Dictionary<string, string> _coinLogs = new();
    private readonly Dictionary<string, string> _guessLogs = new();
    private TimeSpan _nextRefresh;
    private TimeSpan _nextSalary;
    private const int SalaryIntervalSeconds = 600;

    public override void Initialize()
    {
        base.Initialize();

        // Stationary PC.
        SubscribeLocalEvent<RobustOsComputerComponent, BoundUIOpenedEvent>(OnComputerOpened);
        SubscribeLocalEvent<RobustOsComputerComponent, BoundUIClosedEvent>(OnComputerClosed);
        SubscribeLocalEvent<RobustOsComputerComponent, RobustOsUiMessage>(OnComputerMessage);
        SubscribeLocalEvent<RobustOsComputerComponent, InteractHandEvent>(OnComputerInteractHand);

        // PDA.
        SubscribeLocalEvent<RobustOsPdaComponent, BoundUIOpenedEvent>(OnPdaOpened);
        SubscribeLocalEvent<RobustOsPdaComponent, BoundUIClosedEvent>(OnPdaClosed);
        SubscribeLocalEvent<RobustOsPdaComponent, RobustOsUiMessage>(OnPdaMessage);
        SubscribeLocalEvent<RobustOsAiCarComponent, VehicleCanRunEvent>(OnAiCarCanRun);
        SubscribeLocalEvent<RobustOsAiCarComponent, StrappedEvent>(OnAiCarStrapped);

        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestartCleanup);
        _netManager.RegisterNetMessage<MsgRobustOsCharSettings>(HandleCharSettingsMessage);
        InitializeMarket();
        InitializeAtm();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        UpdateMarketDeliveries(frameTime);

        if (_nextSalary == TimeSpan.Zero)
            _nextSalary = _timing.CurTime + TimeSpan.FromSeconds(SalaryIntervalSeconds);
        if (_nextSalary <= _timing.CurTime)
        {
            _nextSalary = _timing.CurTime + TimeSpan.FromSeconds(SalaryIntervalSeconds);
            PaySalaries();
        }

        if (_nextRefresh > _timing.CurTime)
            return;
        _nextRefresh = _timing.CurTime + TimeSpan.FromSeconds(1);

        var pcQuery = EntityQueryEnumerator<RobustOsComputerComponent>();
        while (pcQuery.MoveNext(out var uid, out var comp))
        {
            if (comp.Viewer is not { } viewer || !Exists(viewer))
                continue;
            if (_ui.IsUiOpen(uid, RobustOsUiKey.Key, viewer))
                UpdateComputerUi(uid, comp, viewer);
        }

        var pdaQuery = EntityQueryEnumerator<RobustOsPdaComponent>();
        while (pdaQuery.MoveNext(out var uid, out var comp))
        {
            if (comp.Viewer is not { } viewer || !Exists(viewer))
                continue;
            if (_ui.IsUiOpen(uid, RobustOsUiKey.Key, viewer))
                UpdatePdaUi(uid, comp, viewer);
        }
    }

    private void OnRoundRestartCleanup(RoundRestartCleanupEvent ev)
    {
        _online.Clear();
        _coinLogs.Clear();
        _guessLogs.Clear();
        _nextSalary = TimeSpan.Zero;
    }

    private void PaySalaries()
    {
        foreach (var session in _players.Sessions)
        {
            if (session.AttachedEntity is not { } ent)
                continue;

            if (!_idCard.TryFindIdCard(ent, out var card))
                continue;

            var job = card.Comp.JobPrototype?.Id ?? string.Empty;
            if (string.IsNullOrEmpty(job) &&
                _mind.TryGetMind(session.UserId, out var mindId, out _) &&
                _jobs.MindTryGetJobId(mindId, out var jobProto) &&
                jobProto.HasValue)
            {
                job = jobProto.Value.Id;
            }

            if (string.IsNullOrEmpty(job))
                continue;

            var salary = StationNetSystem.SalaryForJob(job);
            if (salary <= 0)
                continue;

            var accountId = GetActorAccountId(ent, session.UserId);
            var account = _net.GetOrCreateCharacterAccount(accountId, session.UserId, GetActorAccountNickname(ent));
            _net.AddMoney(account, salary);
            if (Exists(ent))
                _popup.PopupEntity($"Зарплата: +{salary} кр.", ent, ent);
        }
    }

    #region Stationary PC

    private void OnComputerOpened(EntityUid uid, RobustOsComputerComponent comp, BoundUIOpenedEvent args)
    {
        if (!args.UiKey.Equals(RobustOsUiKey.Key))
            return;

        comp.Viewer = args.Actor;
        UpdateComputerUi(uid, comp, args.Actor);
    }

    private void OnComputerClosed(EntityUid uid, RobustOsComputerComponent comp, BoundUIClosedEvent args)
    {
        if (!args.UiKey.Equals(RobustOsUiKey.Key))
            return;

        if (comp.Viewer == args.Actor)
            comp.Viewer = null;
        RemoveOnline(args.Actor, uid);
    }

    private void OnComputerMessage(EntityUid uid, RobustOsComputerComponent comp, RobustOsUiMessage msg)
    {
        if (!IsPowered(uid))
            return;

        comp.Viewer = msg.Actor;
        comp.Notice = string.Empty;

        if (msg.Action == RobustOsAction.ScanFingerprint)
        {
            TryFingerprintLogin(uid, comp, msg.Actor);
            UpdateComputerUi(uid, comp, msg.Actor);
            return;
        }

        if (comp.LoggedInUser is null ||
            !TryGetSession(msg.Actor, out var session) ||
            session.UserId != comp.LoggedInUser.Value)
        {
            UpdateComputerUi(uid, comp, msg.Actor);
            return;
        }

        var accountId = GetActorAccountId(msg.Actor, session.UserId);
        HandleDesktopAction(uid, msg, session, false, accountId);
        UpdateComputerUi(uid, comp, msg.Actor);
    }

    private void OnComputerInteractHand(EntityUid uid, RobustOsComputerComponent comp, InteractHandEvent args)
    {
        if (!IsPowered(uid))
            return;

        TryFingerprintLogin(uid, comp, args.User);

        if (!string.IsNullOrEmpty(comp.Notice))
            _popup.PopupEntity(comp.Notice, args.User, args.User);

        comp.Viewer = args.User;
        if (_ui.IsUiOpen(uid, RobustOsUiKey.Key, args.User))
            UpdateComputerUi(uid, comp, args.User);
    }

    private bool TryFingerprintLogin(EntityUid uid, RobustOsComputerComponent comp, EntityUid actor)
    {
        if (_inventory.TryGetSlotEntity(actor, "gloves", out _))
        {
            comp.Notice = "Снимите перчатки для сканирования.";
            return false;
        }

        if (!TryComp<FingerprintComponent>(actor, out var fingerprint) ||
            string.IsNullOrEmpty(fingerprint.Fingerprint))
        {
            comp.Notice = "Отпечаток не считан.";
            return false;
        }

        if (!TryGetSession(actor, out var session))
        {
            comp.Notice = "Не удалось определить учётную запись.";
            return false;
        }

        var accountId = GetActorAccountId(actor, session.UserId);
        var account = _net.GetOrCreateCharacterAccount(accountId, session.UserId, GetActorAccountNickname(actor));
        _net.ApplyPendingCharacterSettings(account, session.UserId, GetActorAccountNickname(actor));
        account.BiometricHash = StationNetSystem.HashFingerprint(fingerprint.Fingerprint);
        _net.Save();

        comp.LoggedInUser = session.UserId;
        comp.Notice = "Доступ разрешён.";
        return true;
    }

    #endregion

    #region PDA

    private void OnPdaOpened(EntityUid uid, RobustOsPdaComponent comp, BoundUIOpenedEvent args)
    {
        if (!args.UiKey.Equals(RobustOsUiKey.Key))
            return;

        comp.Viewer = args.Actor;
        UpdatePdaUi(uid, comp, args.Actor);
    }

    private void OnPdaClosed(EntityUid uid, RobustOsPdaComponent comp, BoundUIClosedEvent args)
    {
        if (!args.UiKey.Equals(RobustOsUiKey.Key))
            return;

        if (comp.Viewer == args.Actor)
            comp.Viewer = null;
        RemoveOnline(args.Actor, uid);
    }

    private void OnPdaMessage(EntityUid uid, RobustOsPdaComponent comp, RobustOsUiMessage msg)
    {
        comp.Viewer = msg.Actor;
        comp.Notice = string.Empty;

        if (msg.Action == RobustOsAction.Logout)
        {
            _ui.CloseUi(uid, RobustOsUiKey.Key, msg.Actor);
            return;
        }

        if (!TryGetSession(msg.Actor, out var session))
            return;

        if (msg.Action is RobustOsAction.UseCharacterAccount or RobustOsAction.CreateRoundAccount)
        {
            TryBindCardAccount(uid, comp, session, msg.Action == RobustOsAction.CreateRoundAccount);
            UpdatePdaUi(uid, comp, msg.Actor);
            return;
        }

        if (comp.BoundAccountId is null)
            TryBindPdaToCardAccount(uid, comp, session, msg.Actor);

        if (comp.BoundAccountId is null ||
            !TryGetPdaCard(uid, out var cardUid) ||
            !TryComp<RobustOsCardAccountComponent>(cardUid, out var cardAccount) ||
            cardAccount.AccountId != comp.BoundAccountId ||
            !CanUseAccount(comp.BoundAccountId, session.UserId, GetActorAccountNickname(msg.Actor)))
        {
            UpdatePdaUi(uid, comp, msg.Actor);
            return;
        }

        HandleDesktopAction(uid, msg, session, true, comp.BoundAccountId);
        UpdatePdaUi(uid, comp, msg.Actor);
    }

    #endregion

    #region Desktop actions

    private void HandleDesktopAction(EntityUid term, RobustOsUiMessage msg, ICommonSession session, bool isPda, string accountId)
    {
        var account = _net.GetOrCreateAccount(accountId);
        if (isPda &&
            TryComp<PdaComponent>(term, out var pdaComponent) &&
            pdaComponent.ContainedId is { } cardEntity &&
            HasComp<IdCardComponent>(cardEntity) &&
            !string.IsNullOrWhiteSpace(pdaComponent.OwnerName))
        {
            _net.SetAccountNickname(account, pdaComponent.OwnerName);
        }
        else if (session.AttachedEntity is { } userEnt)
        {
            _net.SetAccountNickname(account, MetaData(userEnt).EntityName);
        }

        switch (msg.Action)
        {
            case RobustOsAction.UnbindPdas:
            {
                if (isPda)
                    return;
                var count = UnbindPdas(accountId);
                SetNotice(term, isPda, $"Отвязано КПК: {count}.");
                break;
            }
            case RobustOsAction.SetTheme:
            {
                if (!StationNetSystem.Themes.Contains(msg.Argument))
                    return;
                account.Theme = msg.Argument;
                _net.Save();
                SetNotice(term, isPda, "Тема рабочего стола изменена.");
                break;
            }
            case RobustOsAction.SetNickname:
            {
                _net.TrySetNickname(account, msg.Text, out var nickError);
                SetNotice(term, isPda, nickError);
                break;
            }
            case RobustOsAction.Logout:
            {
                if (isPda)
                    return;
                if (TryComp<RobustOsComputerComponent>(term, out var computer))
                {
                    computer.LoggedInUser = null;
                    computer.Notice = string.Empty;
                }
                break;
            }
            case RobustOsAction.Refresh:
                break;
            case RobustOsAction.BuyGame:
            {
                _net.BuyGame(account, msg.Argument, out var buyError);
                SetNotice(term, isPda, buyError);
                break;
            }
            case RobustOsAction.SendChat:
            {
                var text = msg.Text.Trim();
                if (text.Length == 0)
                    return;

                var job = session.AttachedEntity is { } chatUser
                    ? GetJobTitle(chatUser, term, isPda)
                    : string.Empty;

                _net.SendRoundChat(account.Nickname, job, isPda ? "[КПК]" : "[ПК]", text);
                break;
            }
            case RobustOsAction.SendDirect:
            {
                if (!Guid.TryParse(msg.Argument, out var targetGuid))
                {
                    SetNotice(term, isPda, "Получатель не найден.");
                    return;
                }

                var targetId = new NetUserId(targetGuid);
                var targetNick = _players.TryGetSessionById(targetId, out var targetSession) && targetSession != null
                    ? targetSession.Name
                    : targetGuid.ToString();
                _net.SendDirect(session.UserId, targetId, account.Nickname, targetNick, msg.Text, out var dmError);
                if (dmError.Length > 0)
                    SetNotice(term, isPda, dmError);
                break;
            }
            case RobustOsAction.CreatePost:
            {
                _net.CreatePost(session.UserId, account.Nickname, msg.Argument, msg.Text, out var postError);
                SetNotice(term, isPda, postError.Length > 0 ? postError : "Пост опубликован.");
                break;
            }
            case RobustOsAction.AddComment:
            {
                _net.AddComment(session.UserId, account.Nickname, msg.Value, msg.Text, out var commentError);
                if (commentError.Length > 0)
                    SetNotice(term, isPda, commentError);
                break;
            }
            case RobustOsAction.UpvotePost:
            {
                _net.ToggleUpvote(session.UserId, msg.Value);
                break;
            }
            case RobustOsAction.Ss15Action:
            {
                if (!_net.IsOwned(account, StationNetSystem.GameSs15))
                    return;
                _net.ApplySs15Action(accountId, msg.Argument);
                break;
            }
            case RobustOsAction.SubmitMinesweeper:
            {
                if (!_net.IsOwned(account, StationNetSystem.GameMinesweeper))
                    return;
                if (_net.SubmitMinesweeper(accountId, msg.Value))
                    SetNotice(term, isPda, "Рекорд сапёра сохранён.");
                break;
            }
            case RobustOsAction.SubmitClicker:
            {
                if (!_net.IsOwned(account, StationNetSystem.GameClicker))
                    return;
                if (_net.SubmitClicker(accountId, msg.Value))
                    SetNotice(term, isPda, "Рекорд кликера сохранён.");
                break;
            }
            case RobustOsAction.BindVehicle:
            case RobustOsAction.UnbindVehicle:
            case RobustOsAction.ToggleVehicleAi:
                HandleVehicleAction(term, isPda, msg, session, msg.Actor);
                break;
            case RobustOsAction.BuyMarketItem:
                HandleMarketAction(term, isPda, msg, session, msg.Actor, accountId);
                break;
            case RobustOsAction.SetPin:
            {
                _net.SetPin(account, msg.Argument, out var pinError);
                SetNotice(term, isPda, pinError);
                break;
            }
            case RobustOsAction.TransferMoney:
            {
                _net.TransferMoney(accountId, msg.Argument, msg.Value, out var transferError);
                SetNotice(term, isPda, transferError);
                break;
            }
            case RobustOsAction.SubmitCoin:
            {
                if (!_net.IsOwned(account, StationNetSystem.GameCoin))
                    return;
                var heads = msg.Argument != "tails";
                var won = _net.SubmitCoin(accountId, heads, out _, out var streak);
                var side = heads ? "орёл" : "решка";
                _coinLogs[accountId] = won
                    ? $"Вы поставили на {side}. Победа! Серия: {streak}."
                    : $"Вы поставили на {side}. Проигрыш. Серия сброшена.";
                break;
            }
            case RobustOsAction.SubmitGuess:
            {
                if (!_net.IsOwned(account, StationNetSystem.GameGuess))
                    return;
                if (!int.TryParse(msg.Argument.Trim(), out var guess))
                {
                    SetNotice(term, isPda, "Введите число от 1 до 100.");
                    break;
                }
                _net.SubmitGuess(accountId, guess, out _, out _, out var guessMessage);
                _guessLogs[accountId] = guessMessage;
                break;
            }
        }
    }

    private int UnbindPdas(string accountId)
    {
        var targets = new List<EntityUid>();
        var query = EntityQueryEnumerator<RobustOsPdaComponent>();
        while (query.MoveNext(out var uid, out var pda))
        {
            if (pda.BoundAccountId == accountId)
                targets.Add(uid);
        }

        foreach (var uid in targets)
        {
            var pda = Comp<RobustOsPdaComponent>(uid);
            pda.BoundAccountId = null;
            pda.Notice = "КПК отвязан от учётной записи.";
            if (pda.Viewer is { } viewer && _ui.IsUiOpen(uid, RobustOsUiKey.Key, viewer))
                UpdatePdaUi(uid, pda, viewer);
        }

        return targets.Count;
    }

    private void SetNotice(EntityUid term, bool isPda, string text)
    {
        if (isPda)
        {
            if (TryComp<RobustOsPdaComponent>(term, out var pda))
                pda.Notice = text;
            return;
        }

        if (TryComp<RobustOsComputerComponent>(term, out var computer))
            computer.Notice = text;
    }

    #endregion

    #region Char settings (lobby)

    private void HandleCharSettingsMessage(MsgRobustOsCharSettings message)
    {
        var session = _players.GetSessionById(message.MsgChannel.UserId);
        if (session == null)
            return;

        var userId = session.UserId;
        var characterName = message.CharacterName?.Trim() ?? string.Empty;

        var response = new MsgRobustOsCharSettings
        {
            CharacterName = characterName,
            Action = message.Action
        };

        switch (message.Action)
        {
            case RobustOsCharSettingsAction.Get:
                var (nick, pinSet) = _net.GetPendingCharacterSettings(userId, characterName);
                response.Success = true;
                response.Nickname = nick;
                response.PinSet = pinSet;
                break;
            case RobustOsCharSettingsAction.SetNickname:
                if (_net.TrySetPendingCharacterNickname(userId, characterName, message.Value, out var nickError))
                {
                    response.Success = true;
                    response.Error = nickError;
                }
                else
                {
                    response.Success = false;
                    response.Error = nickError;
                }
                var (n, _) = _net.GetPendingCharacterSettings(userId, characterName);
                response.Nickname = n;
                response.PinSet = _net.GetPendingCharacterSettings(userId, characterName).PinSet;
                break;
            case RobustOsCharSettingsAction.SetPin:
                if (_net.TrySetPendingCharacterPin(userId, characterName, message.Value, out var pinError))
                {
                    response.Success = true;
                    response.Error = pinError;
                }
                else
                {
                    response.Success = false;
                    response.Error = pinError;
                }
                var (nn, pp) = _net.GetPendingCharacterSettings(userId, characterName);
                response.Nickname = nn;
                response.PinSet = pp;
                break;
        }

        _netManager.ServerSendMessage(response, session.Channel);
    }

    #endregion

    #region State building

    private void UpdateComputerUi(EntityUid uid, RobustOsComputerComponent comp, EntityUid actor)
    {
        if (!_ui.IsUiOpen(uid, RobustOsUiKey.Key, actor))
            return;

        var state = BuildComputerState(uid, comp, actor);
        if (state.Stage == RobustOsStage.Desktop)
            RegisterOnline(actor, uid, false);
        else
            RemoveOnline(actor, uid);
        _ui.SetUiState(uid, RobustOsUiKey.Key, state);
    }

    private void UpdatePdaUi(EntityUid uid, RobustOsPdaComponent comp, EntityUid actor)
    {
        if (!_ui.IsUiOpen(uid, RobustOsUiKey.Key, actor))
            return;

        if (comp.BoundAccountId is null && TryGetSession(actor, out var session))
            TryBindPdaToCardAccount(uid, comp, session, actor);

        var state = BuildPdaState(uid, comp, actor);
        if (state.Stage == RobustOsStage.Desktop)
            RegisterOnline(actor, uid, true);
        else
            RemoveOnline(actor, uid);
        _ui.SetUiState(uid, RobustOsUiKey.Key, state);
    }

    private bool TryBindPdaToCardAccount(EntityUid uid, RobustOsPdaComponent comp, ICommonSession session, EntityUid actor)
    {
        if (comp.BoundAccountId is not null)
            return false;

        if (!TryGetPdaCard(uid, out var cardUid))
            return false;

        if (!TryComp<RobustOsCardAccountComponent>(cardUid, out var cardAccount) ||
            string.IsNullOrEmpty(cardAccount.AccountId))
            return false;

        if (!CanUseAccount(cardAccount.AccountId, session.UserId, GetActorAccountNickname(actor)))
        {
            comp.Notice = "ID-карта привязана к другой учётной записи.";
            return false;
        }

        comp.BoundAccountId = cardAccount.AccountId;
        comp.Notice = "КПК привязан к ID-карте.";
        return true;
    }

    private bool TryBindCardAccount(EntityUid uid, RobustOsPdaComponent comp, ICommonSession session, bool roundOnly)
    {
        if (comp.BoundAccountId is not null)
        {
            comp.Notice = "КПК уже привязан к аккаунту.";
            return false;
        }

        if (!TryGetPdaCard(uid, out var cardUid))
        {
            comp.Notice = "Вставьте ID-карту в КПК.";
            return false;
        }

        if (TryComp<RobustOsCardAccountComponent>(cardUid, out var existing) &&
            !string.IsNullOrEmpty(existing.AccountId))
        {
            if (session.AttachedEntity is not { } pcActor ||
                !CanUseAccount(existing.AccountId, session.UserId, GetActorAccountNickname(pcActor)))
            {
                comp.Notice = "ID-карта привязана к другой учётной записи.";
                return false;
            }

            comp.BoundAccountId = existing.AccountId;
            comp.Notice = "КПК привязан к ID-карте.";
            return true;
        }

        var nick = GetCardDisplayName(cardUid, uid);
        string accountId;
        if (roundOnly)
        {
            accountId = _net.CreateRoundAccount(session.UserId, nick).AccountId;
        }
        else
        {
            accountId = MakeCharacterAccountId(session.UserId, nick);
            var account = _net.GetOrCreateCharacterAccount(accountId, session.UserId, nick);
            _net.ApplyPendingCharacterSettings(account, session.UserId, nick);
        }

        var cardAccount = EnsureComp<RobustOsCardAccountComponent>(cardUid);
        cardAccount.AccountId = accountId;
        cardAccount.RoundOnly = roundOnly;
        comp.BoundAccountId = accountId;
        comp.Notice = roundOnly
            ? "Создан аккаунт на 1 раунд и привязан к ID-карте."
            : "Аккаунт персонажа привязан к ID-карте.";
        return true;
    }

    private bool TryGetPdaCard(EntityUid pdaUid, out EntityUid cardUid)
    {
        cardUid = EntityUid.Invalid;
        if (!TryComp<PdaComponent>(pdaUid, out var pda) ||
            pda.ContainedId is not { } card ||
            !HasComp<IdCardComponent>(card))
            return false;

        cardUid = card;
        return true;
    }

    private string GetCardDisplayName(EntityUid cardUid, EntityUid pdaUid)
    {
        if (TryComp<PdaComponent>(pdaUid, out var pda) && !string.IsNullOrWhiteSpace(pda.OwnerName))
            return pda.OwnerName.Trim();

        if (TryComp<IdCardComponent>(cardUid, out var card))
        {
            var fullName = _idCard.GetFullName(cardUid, card);
            if (!string.IsNullOrWhiteSpace(fullName))
                return fullName.Trim();
        }

        var entityName = MetaData(cardUid).EntityName;
        return string.IsNullOrWhiteSpace(entityName) ? "Неизвестный" : entityName.Trim();
    }

    private static string MakeCharacterAccountId(NetUserId userId, string name)
    {
        name = (name ?? string.Empty).Trim().ToLowerInvariant();
        if (name.Length == 0)
            name = "unknown";
        return $"char:{userId}:{name}";
    }

    private string GetActorAccountNickname(EntityUid actor)
    {
        if (_idCard.TryFindIdCard(actor, out var idCard))
        {
            var fullName = _idCard.GetFullName(idCard.Owner, idCard.Comp);
            if (!string.IsNullOrWhiteSpace(fullName))
                return fullName.Trim();
        }

        return MetaData(actor).EntityName;
    }

    /// <summary>
    /// Resolves the SpaceOS account of a character: the account bound to the ID card,
    /// or the persistent character account when no card is present.
    /// </summary>
    public string GetActorAccountId(EntityUid actor, NetUserId userId)
    {
        if (_idCard.TryFindIdCard(actor, out var idCard))
            return GetCharacterAccountId(idCard.Owner, userId, GetActorAccountNickname(actor));

        return MakeCharacterAccountId(userId, MetaData(actor).EntityName);
    }

    private string GetCharacterAccountId(EntityUid cardUid, NetUserId userId, string name)
    {
        if (TryComp<RobustOsCardAccountComponent>(cardUid, out var cardAccount) &&
            !string.IsNullOrEmpty(cardAccount.AccountId) &&
            CanUseAccount(cardAccount.AccountId, userId, name))
            return cardAccount.AccountId;

        return MakeCharacterAccountId(userId, name);
    }

    /// <summary>
    /// An account can be used only by the player and the character it was created for.
    /// </summary>
    private bool CanUseAccount(string accountId, NetUserId userId, string characterName)
    {
        if (!_net.TryGetAccount(accountId, out var account))
            return false;

        if (account.UserId != userId.ToString())
            return false;

        if (!string.IsNullOrWhiteSpace(account.CharacterName) &&
            !string.Equals(account.CharacterName.Trim(), characterName.Trim(), StringComparison.OrdinalIgnoreCase))
            return false;

        return true;
    }

    /// <summary>
    /// Returns the account of the character played by the session.
    /// </summary>
    public RobustOsAccount GetOrCreateActorAccount(ICommonSession session)
    {
        if (session.AttachedEntity is { Valid: true } actor)
        {
            var accountId = GetActorAccountId(actor, session.UserId);
            return _net.GetOrCreateCharacterAccount(accountId, session.UserId, GetActorAccountNickname(actor));
        }

        var fallbackId = MakeCharacterAccountId(session.UserId, session.Name);
        return _net.GetOrCreateCharacterAccount(fallbackId, session.UserId, session.Name);
    }

    private RobustOsUiState BuildComputerState(EntityUid uid, RobustOsComputerComponent comp, EntityUid actor)
    {
        var state = new RobustOsUiState
        {
            Stage = RobustOsStage.Fingerprint,
            IsPda = false,
            DeviceName = "Стационарный ПК",
            Notice = comp.Notice,
            Clock = DateTime.Now.ToString("HH:mm")
        };

        if (!TryGetSession(actor, out var session))
            return state;

        if (comp.LoggedInUser is null || comp.LoggedInUser.Value != session.UserId)
        {
            state.MyId = session.UserId.ToString();
            return state;
        }

        var accountId = GetActorAccountId(actor, session.UserId);
        var account = _net.GetOrCreateCharacterAccount(accountId, session.UserId, GetActorAccountNickname(actor));
        state.Stage = RobustOsStage.Desktop;
        FillDesktopState(state, session.UserId, accountId, account, uid, actor, false);
        return state;
    }

    private RobustOsUiState BuildPdaState(EntityUid uid, RobustOsPdaComponent comp, EntityUid actor)
    {
        var state = new RobustOsUiState
        {
            Stage = RobustOsStage.BindCard,
            IsPda = true,
            DeviceName = "КПК",
            Notice = comp.Notice,
            Clock = DateTime.Now.ToString("HH:mm")
        };

        if (!TryGetSession(actor, out var session))
            return state;

        var hasCard = TryGetPdaCard(uid, out var cardUid);
        if (comp.BoundAccountId is null)
        {
            if (hasCard &&
                TryComp<RobustOsCardAccountComponent>(cardUid, out var boundCard) &&
                !string.IsNullOrEmpty(boundCard.AccountId))
            {
                if (!CanUseAccount(boundCard.AccountId, session.UserId, GetActorAccountNickname(actor)))
                {
                    state.HasIdCard = true;
                    state.IdCardName = GetCardDisplayName(cardUid, uid);
                    state.Notice = "ID-карта привязана к другой учётной записи.";
                    return state;
                }

                comp.BoundAccountId = boundCard.AccountId;
            }
            else
            {
                if (!hasCard)
                {
                    if (string.IsNullOrEmpty(state.Notice))
                        state.Notice = "Вставьте ID-карту в КПК, чтобы привязать его.";
                    return state;
                }

                state.HasIdCard = true;
                state.IdCardName = GetCardDisplayName(cardUid, uid);
                if (string.IsNullOrEmpty(state.Notice))
                    state.Notice = "ID-карта вставлена. Выберите аккаунт персонажа или аккаунт на 1 раунд.";
                return state;
            }
        }

        if (!hasCard)
        {
            state.Stage = RobustOsStage.NeedId;
            if (string.IsNullOrEmpty(state.Notice))
                state.Notice = "Вставьте ID-карту.";
            return state;
        }

        if (!TryComp<RobustOsCardAccountComponent>(cardUid, out var cardAccount) ||
            cardAccount.AccountId != comp.BoundAccountId ||
            !CanUseAccount(comp.BoundAccountId, session.UserId, GetActorAccountNickname(actor)))
        {
            state.Stage = RobustOsStage.Locked;
            state.Notice = "КПК привязан к другому аккаунту. Вставьте его ID-карту или отвяжите КПК на стационарном ПК.";
            return state;
        }

        var nick = GetCardDisplayName(cardUid, uid);
        var account = _net.GetOrCreateCharacterAccount(comp.BoundAccountId, session.UserId, nick);
        state.Stage = RobustOsStage.Desktop;
        FillDesktopState(state, session.UserId, comp.BoundAccountId, account, uid, actor, true);
        return state;
    }

    private void FillDesktopState(
        RobustOsUiState state,
        NetUserId userId,
        string accountId,
        RobustOsAccount account,
        EntityUid term,
        EntityUid actor,
        bool isPda)
    {
        state.MyId = userId.ToString();
        state.Nickname = string.IsNullOrWhiteSpace(account.Nickname)
            ? MetaData(actor).EntityName
            : account.Nickname;
        state.Theme = account.Theme;
        state.FingerprintBound = account.BiometricHash != null;
        state.BoundPdaCount = CountBoundPdas(accountId);
        state.Money = account.Money;
        state.Store = _net.GetStore(account);
        state.Library = new List<string>(account.OwnedGames);
        state.OnlineUsers = BuildOnlineUsers();
        state.RoundChat = _net.GetRoundChat();
        state.DirectMessages = _net.GetDirectMessages(userId);
        state.Posts = _net.GetPosts(userId);
        state.ClickerScores = _net.GetClickerScores();
        state.MinesweeperScores = _net.GetMinesweeperScores();
        state.Ss15Scores = _net.GetSs15Scores();
        state.MySs15Rounds = account.Ss15Rounds;
        state.MyMinesweeperBest = account.MinesweeperBest;
        state.MyClickerBest = account.ClickerBest;
        state.MyCoinBest = account.CoinBest;
        state.MyGuessBest = account.GuessBest;
        state.CoinStreak = _net.GetCoinStreak(accountId);
        _coinLogs.TryGetValue(accountId, out var coinLog);
        state.CoinLog = coinLog ?? string.Empty;
        _guessLogs.TryGetValue(accountId, out var guessLog);
        state.GuessLog = guessLog ?? string.Empty;
        state.PinSet = !string.IsNullOrEmpty(account.Pin);
        state.CoinScores = _net.GetCoinScores();
        state.GuessScores = _net.GetGuessScores();
        state.JobTitle = GetJobTitle(actor, term, isPda);
        state.DepartmentName = GetDepartmentName(GetDepartment(actor, term, isPda));
        state.Ss15 = _net.GetSs15State(accountId);
        state.Vehicles = BuildVehicleList(userId);
        state.HasIdCard = TryGetCardName(term, actor, isPda, out var cardName);
        state.IdCardName = cardName;
        state.Market = BuildMarketList();
        state.Deliveries = BuildDeliveryList(userId);
        state.NicknameCustom = account.CustomNickname;
        state.RoundAccount = account.RoundOnly;
        state.Clock = DateTime.Now.ToString("HH:mm");
    }

    private int CountBoundPdas(string accountId)
    {
        var count = 0;
        var query = EntityQueryEnumerator<RobustOsPdaComponent>();
        while (query.MoveNext(out _, out var pda))
        {
            if (pda.BoundAccountId == accountId)
                count++;
        }

        return count;
    }

    private List<RobustOsUserInfo> BuildOnlineUsers()
    {
        var result = new List<RobustOsUserInfo>();
        foreach (var pair in _online.ToList())
        {
            var entry = pair.Value;
            if (!_players.TryGetSessionById(entry.UserId, out var session) || session == null)
            {
                _online.Remove(pair.Key);
                continue;
            }

            if (!Exists(entry.Terminal) || !_ui.IsUiOpen(entry.Terminal, RobustOsUiKey.Key))
            {
                _online.Remove(pair.Key);
                continue;
            }

            var nick = session.Name;
            if (session.AttachedEntity is { } onlineEnt)
            {
                var onlineAccountId = GetActorAccountId(onlineEnt, entry.UserId);
                if (_net.TryGetAccount(onlineAccountId, out var acc) && !string.IsNullOrWhiteSpace(acc.Nickname))
                    nick = acc.Nickname;
            }

            var job = string.Empty;
            if (session.AttachedEntity is { } ent)
                job = GetJobTitle(ent, entry.Terminal, entry.IsPda);

            result.Add(new RobustOsUserInfo
            {
                Id = entry.UserId.ToString(),
                Nick = nick,
                Job = job,
                Device = entry.IsPda ? "[КПК]" : "[ПК]"
            });
        }

        return result;
    }

    #endregion

    #region Helpers

    private bool TryGetSession(EntityUid actor, [NotNullWhen(true)] out ICommonSession? session)
    {
        return _players.TryGetSessionByEntity(actor, out session);
    }

    private void RegisterOnline(EntityUid actor, EntityUid terminal, bool isPda)
    {
        if (!TryGetSession(actor, out var session))
            return;

        _online[session.UserId] = new OnlineEntry
        {
            UserId = session.UserId,
            Terminal = terminal,
            IsPda = isPda
        };
    }

    private void RemoveOnline(EntityUid actor, EntityUid terminal)
    {
        if (!TryGetSession(actor, out var session))
            return;

        if (_online.TryGetValue(session.UserId, out var entry) && entry.Terminal == terminal)
            _online.Remove(session.UserId);
    }

    private bool IsPowered(EntityUid uid)
    {
        return !TryComp<ApcPowerReceiverComponent>(uid, out var power) || power.Powered;
    }

    private static string GetDepartmentName(string department)
    {
        return department switch
        {
            "Cargo" => "Снабжение",
            "Command" => "Командование",
            "Engineering" => "Инженерия",
            "Medical" => "Медицина",
            "Science" => "Наука",
            "Security" => "Служба безопасности",
            "Service" => "Сервис",
            "Civilian" => "Гражданские",
            "" => "Не указан",
            _ => department
        };
    }

    private List<string> GetDepartments(EntityUid actor, EntityUid terminal, bool isPda)
    {
        if (isPda &&
            TryComp<PdaComponent>(terminal, out var pda) &&
            pda.ContainedId is { } cardId &&
            TryComp<IdCardComponent>(cardId, out var pdaCard))
        {
            return pdaCard.JobDepartments.Select(d => d.ToString()).ToList();
        }

        if (_idCard.TryFindIdCard(actor, out var idCard))
            return idCard.Comp.JobDepartments.Select(d => d.ToString()).ToList();

        return new List<string>();
    }

    private string GetDepartment(EntityUid actor, EntityUid terminal, bool isPda)
    {
        return GetDepartments(actor, terminal, isPda).FirstOrDefault() ?? string.Empty;
    }

    private string GetJobTitle(EntityUid actor, EntityUid terminal, bool isPda)
    {
        if (isPda &&
            TryComp<PdaComponent>(terminal, out var pda) &&
            pda.ContainedId is { } cardId &&
            TryComp<IdCardComponent>(cardId, out var card))
        {
            return card.LocalizedJobTitle ?? string.Empty;
        }

        if (_idCard.TryFindIdCard(actor, out var idCard))
            return idCard.Comp.LocalizedJobTitle ?? string.Empty;

        return string.Empty;
    }

    #endregion
}
