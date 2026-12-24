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
using Content.Shared.PDA;
using Content.Shared.Popups;
using Content.Shared.StationOS;
using Content.Shared.UserInterface;
using Content.Shared.Vehicle;
using Robust.Server.GameObjects;
using Robust.Server.Player;
using Robust.Shared.GameObjects;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server.StationOS;

/// <summary>
/// Per-terminal SpaceOS logic: fingerprint login on PCs, ID card and binding checks on PDAs,
/// desktop actions, store, Quacker messenger, RediStation forum and mini-game records.
/// </summary>
public sealed partial class StationOsSystem : EntitySystem
{
    [Dependency] private StationNetSystem _net = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private IdCardSystem _idCard = default!;
    [Dependency] private IGameTiming _timing = default!;

    private sealed class OnlineEntry
    {
        public NetUserId UserId;
        public EntityUid Terminal;
        public bool IsPda;
    }

    private readonly Dictionary<NetUserId, OnlineEntry> _online = new();
    private TimeSpan _nextRefresh;

    public override void Initialize()
    {
        base.Initialize();

        // Stationary PC.
        SubscribeLocalEvent<StationOsComputerComponent, BoundUIOpenedEvent>(OnComputerOpened);
        SubscribeLocalEvent<StationOsComputerComponent, BoundUIClosedEvent>(OnComputerClosed);
        SubscribeLocalEvent<StationOsComputerComponent, StationOsUiMessage>(OnComputerMessage);
        SubscribeLocalEvent<StationOsComputerComponent, InteractHandEvent>(OnComputerInteractHand);

        // PDA.
        SubscribeLocalEvent<StationOsPdaComponent, BoundUIOpenedEvent>(OnPdaOpened);
        SubscribeLocalEvent<StationOsPdaComponent, BoundUIClosedEvent>(OnPdaClosed);
        SubscribeLocalEvent<StationOsPdaComponent, StationOsUiMessage>(OnPdaMessage);
        SubscribeLocalEvent<StationOsAiCarComponent, VehicleCanRunEvent>(OnAiCarCanRun);
        SubscribeLocalEvent<StationOsAiCarComponent, StrappedEvent>(OnAiCarStrapped);

        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestartCleanup);
        InitializeMarket();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        UpdateMarketDeliveries(frameTime);

        if (_nextRefresh > _timing.CurTime)
            return;
        _nextRefresh = _timing.CurTime + TimeSpan.FromSeconds(1);

        var pcQuery = EntityQueryEnumerator<StationOsComputerComponent>();
        while (pcQuery.MoveNext(out var uid, out var comp))
        {
            if (comp.Viewer is not { } viewer || !Exists(viewer))
                continue;
            if (_ui.IsUiOpen(uid, StationOsUiKey.Key, viewer))
                UpdateComputerUi(uid, comp, viewer);
        }

        var pdaQuery = EntityQueryEnumerator<StationOsPdaComponent>();
        while (pdaQuery.MoveNext(out var uid, out var comp))
        {
            if (comp.Viewer is not { } viewer || !Exists(viewer))
                continue;
            if (_ui.IsUiOpen(uid, StationOsUiKey.Key, viewer))
                UpdatePdaUi(uid, comp, viewer);
        }
    }

    private void OnRoundRestartCleanup(RoundRestartCleanupEvent ev)
    {
        _online.Clear();
    }

    #region Stationary PC

    private void OnComputerOpened(EntityUid uid, StationOsComputerComponent comp, BoundUIOpenedEvent args)
    {
        if (!args.UiKey.Equals(StationOsUiKey.Key))
            return;

        comp.Viewer = args.Actor;
        UpdateComputerUi(uid, comp, args.Actor);
    }

    private void OnComputerClosed(EntityUid uid, StationOsComputerComponent comp, BoundUIClosedEvent args)
    {
        if (!args.UiKey.Equals(StationOsUiKey.Key))
            return;

        if (comp.Viewer == args.Actor)
            comp.Viewer = null;
        RemoveOnline(args.Actor, uid);
    }

    private void OnComputerMessage(EntityUid uid, StationOsComputerComponent comp, StationOsUiMessage msg)
    {
        if (!IsPowered(uid))
            return;

        comp.Viewer = msg.Actor;
        comp.Notice = string.Empty;

        if (msg.Action == StationOsAction.ScanFingerprint)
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

        HandleDesktopAction(uid, msg, session, false);
        UpdateComputerUi(uid, comp, msg.Actor);
    }

    private void OnComputerInteractHand(EntityUid uid, StationOsComputerComponent comp, InteractHandEvent args)
    {
        if (!IsPowered(uid))
            return;

        TryFingerprintLogin(uid, comp, args.User);

        if (!string.IsNullOrEmpty(comp.Notice))
            _popup.PopupEntity(comp.Notice, args.User, args.User);

        comp.Viewer = args.User;
        if (_ui.IsUiOpen(uid, StationOsUiKey.Key, args.User))
            UpdateComputerUi(uid, comp, args.User);
    }

    private bool TryFingerprintLogin(EntityUid uid, StationOsComputerComponent comp, EntityUid actor)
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

        var account = _net.GetOrCreateAccount(session.UserId);
        _net.SetAccountNickname(account, MetaData(actor).EntityName);
        account.BiometricHash = StationNetSystem.HashFingerprint(fingerprint.Fingerprint);
        _net.Save();

        comp.LoggedInUser = session.UserId;
        comp.Notice = "Доступ разрешён.";
        return true;
    }

    #endregion

    #region PDA

    private void OnPdaOpened(EntityUid uid, StationOsPdaComponent comp, BoundUIOpenedEvent args)
    {
        if (!args.UiKey.Equals(StationOsUiKey.Key))
            return;

        comp.Viewer = args.Actor;
        UpdatePdaUi(uid, comp, args.Actor);
    }

    private void OnPdaClosed(EntityUid uid, StationOsPdaComponent comp, BoundUIClosedEvent args)
    {
        if (!args.UiKey.Equals(StationOsUiKey.Key))
            return;

        if (comp.Viewer == args.Actor)
            comp.Viewer = null;
        RemoveOnline(args.Actor, uid);
    }

    private void OnPdaMessage(EntityUid uid, StationOsPdaComponent comp, StationOsUiMessage msg)
    {
        comp.Viewer = msg.Actor;
        comp.Notice = string.Empty;

        if (msg.Action == StationOsAction.Logout)
        {
            _ui.CloseUi(uid, StationOsUiKey.Key, msg.Actor);
            return;
        }

        if (!TryGetSession(msg.Actor, out var session))
            return;

        if (comp.BoundUser is null)
            TryBindPdaByCard(uid, comp, session);

        if (comp.BoundUser is null || comp.BoundUser.Value != session.UserId)
        {
            UpdatePdaUi(uid, comp, msg.Actor);
            return;
        }

        if (!TryComp<PdaComponent>(uid, out var pda) ||
            pda.ContainedId is not { } cardUid ||
            !TryComp<IdCardComponent>(cardUid, out _))
        {
            UpdatePdaUi(uid, comp, msg.Actor);
            return;
        }

        HandleDesktopAction(uid, msg, session, true);
        UpdatePdaUi(uid, comp, msg.Actor);
    }

    #endregion

    #region Desktop actions

    private void HandleDesktopAction(EntityUid term, StationOsUiMessage msg, ICommonSession session, bool isPda)
    {
        var account = _net.GetOrCreateAccount(session.UserId);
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
            case StationOsAction.UnbindPdas:
            {
                if (isPda)
                    return;
                var count = UnbindPdas(session.UserId);
                SetNotice(term, isPda, $"Отвязано КПК: {count}.");
                break;
            }
            case StationOsAction.SetTheme:
            {
                if (!StationNetSystem.Themes.Contains(msg.Argument))
                    return;
                account.Theme = msg.Argument;
                _net.Save();
                SetNotice(term, isPda, "Тема рабочего стола изменена.");
                break;
            }
            case StationOsAction.SetNickname:
            {
                _net.TrySetNickname(account, msg.Text, out var nickError);
                SetNotice(term, isPda, nickError);
                break;
            }
            case StationOsAction.Logout:
            {
                if (isPda)
                    return;
                if (TryComp<StationOsComputerComponent>(term, out var computer))
                {
                    computer.LoggedInUser = null;
                    computer.Notice = string.Empty;
                }
                break;
            }
            case StationOsAction.Refresh:
                break;
            case StationOsAction.BuyGame:
            {
                _net.BuyGame(account, msg.Argument, out var buyError);
                SetNotice(term, isPda, buyError);
                break;
            }
            case StationOsAction.SendChat:
            {
                var text = msg.Text.Trim();
                if (text.Length == 0)
                    return;

                var job = session.AttachedEntity is { } chatUser
                    ? GetJobTitle(chatUser, term, isPda)
                    : string.Empty;

                _net.SendRoundChat(account.Nickname, job, isPda ? "[КПК]" : "[ПК]", text);
                account.ActivityPoints += 1;
                _net.Save();
                break;
            }
            case StationOsAction.SendDirect:
            {
                if (!Guid.TryParse(msg.Argument, out var targetGuid))
                {
                    SetNotice(term, isPda, "Получатель не найден.");
                    return;
                }

                _net.SendDirect(session.UserId, new NetUserId(targetGuid), msg.Text, out var dmError);
                if (dmError.Length > 0)
                    SetNotice(term, isPda, dmError);
                break;
            }
            case StationOsAction.CreatePost:
            {
                _net.CreatePost(session.UserId, msg.Argument, msg.Text, out var postError);
                SetNotice(term, isPda, postError.Length > 0 ? postError : "Пост опубликован.");
                break;
            }
            case StationOsAction.AddComment:
            {
                _net.AddComment(session.UserId, msg.Value, msg.Text, out var commentError);
                if (commentError.Length > 0)
                    SetNotice(term, isPda, commentError);
                break;
            }
            case StationOsAction.UpvotePost:
            {
                _net.ToggleUpvote(session.UserId, msg.Value);
                break;
            }
            case StationOsAction.Ss15Action:
            {
                if (!_net.IsOwned(account, StationNetSystem.GameSs15))
                    return;
                _net.ApplySs15Action(session.UserId, msg.Argument);
                break;
            }
            case StationOsAction.SubmitMinesweeper:
            {
                if (!_net.IsOwned(account, StationNetSystem.GameMinesweeper))
                    return;
                if (_net.SubmitMinesweeper(session.UserId, msg.Value))
                    SetNotice(term, isPda, "Рекорд сапёра сохранён.");
                break;
            }
            case StationOsAction.SubmitClicker:
            {
                if (!_net.IsOwned(account, StationNetSystem.GameClicker))
                    return;
                if (_net.SubmitClicker(session.UserId, msg.Value))
                    SetNotice(term, isPda, "Рекорд кликера сохранён.");
                break;
            }
            case StationOsAction.BindVehicle:
            case StationOsAction.UnbindVehicle:
            case StationOsAction.ToggleVehicleAi:
                HandleVehicleAction(term, isPda, msg, session, msg.Actor);
                break;
            case StationOsAction.BuyMarketItem:
                HandleMarketAction(term, isPda, msg, session, msg.Actor);
                break;
        }
    }

    private int UnbindPdas(NetUserId userId)
    {
        var targets = new List<EntityUid>();
        var query = EntityQueryEnumerator<StationOsPdaComponent>();
        while (query.MoveNext(out var uid, out var pda))
        {
            if (pda.BoundUser == userId)
                targets.Add(uid);
        }

        foreach (var uid in targets)
        {
            var pda = Comp<StationOsPdaComponent>(uid);
            pda.BoundUser = null;
            pda.Notice = "КПК отвязан от учётной записи.";
            if (pda.Viewer is { } viewer && _ui.IsUiOpen(uid, StationOsUiKey.Key, viewer))
                UpdatePdaUi(uid, pda, viewer);
        }

        return targets.Count;
    }

    private void SetNotice(EntityUid term, bool isPda, string text)
    {
        if (isPda)
        {
            if (TryComp<StationOsPdaComponent>(term, out var pda))
                pda.Notice = text;
            return;
        }

        if (TryComp<StationOsComputerComponent>(term, out var computer))
            computer.Notice = text;
    }

    #endregion

    #region State building

    private void UpdateComputerUi(EntityUid uid, StationOsComputerComponent comp, EntityUid actor)
    {
        if (!_ui.IsUiOpen(uid, StationOsUiKey.Key, actor))
            return;

        var state = BuildComputerState(uid, comp, actor);
        if (state.Stage == StationOsStage.Desktop)
            RegisterOnline(actor, uid, false);
        else
            RemoveOnline(actor, uid);
        _ui.SetUiState(uid, StationOsUiKey.Key, state);
    }

    private void UpdatePdaUi(EntityUid uid, StationOsPdaComponent comp, EntityUid actor)
    {
        if (!_ui.IsUiOpen(uid, StationOsUiKey.Key, actor))
            return;

        if (comp.BoundUser is null && TryGetSession(actor, out var session))
            TryBindPdaByCard(uid, comp, session);

        var state = BuildPdaState(uid, comp, actor);
        if (state.Stage == StationOsStage.Desktop)
            RegisterOnline(actor, uid, true);
        else
            RemoveOnline(actor, uid);
        _ui.SetUiState(uid, StationOsUiKey.Key, state);
    }

    private bool TryBindPdaByCard(EntityUid uid, StationOsPdaComponent comp, ICommonSession session)
    {
        if (comp.BoundUser is not null)
            return false;

        if (!TryComp<PdaComponent>(uid, out var pda) ||
            pda.ContainedId is not { } cardUid ||
            !HasComp<IdCardComponent>(cardUid))
        {
            return false;
        }

        var nick = string.IsNullOrWhiteSpace(pda.OwnerName) ? "Неизвестный" : pda.OwnerName.Trim();
        var account = _net.GetOrCreateAccount(session.UserId);
        _net.SetAccountNickname(account, nick);
        comp.BoundUser = session.UserId;
        comp.Notice = "КПК привязан к ID-карте.";
        return true;
    }

    private StationOsUiState BuildComputerState(EntityUid uid, StationOsComputerComponent comp, EntityUid actor)
    {
        var state = new StationOsUiState
        {
            Stage = StationOsStage.Fingerprint,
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

        var account = _net.GetOrCreateAccount(session.UserId);
        state.Stage = StationOsStage.Desktop;
        FillDesktopState(state, session.UserId, account, uid, actor, false);
        return state;
    }

    private StationOsUiState BuildPdaState(EntityUid uid, StationOsPdaComponent comp, EntityUid actor)
    {
        var state = new StationOsUiState
        {
            Stage = StationOsStage.BindCard,
            IsPda = true,
            DeviceName = "КПК",
            Notice = comp.Notice,
            Clock = DateTime.Now.ToString("HH:mm")
        };

        if (!TryGetSession(actor, out var session))
            return state;

        if (comp.BoundUser is null)
        {
            if (string.IsNullOrEmpty(state.Notice))
                state.Notice = "Вставьте ID-карту в КПК, чтобы привязать его.";
            return state;
        }

        if (comp.BoundUser.Value != session.UserId)
        {
            state.Stage = StationOsStage.Locked;
            state.Notice = "КПК привязан к другой учётной записи. Отвяжите его на стационарном ПК.";
            return state;
        }

        if (!TryComp<PdaComponent>(uid, out var pda) ||
            pda.ContainedId is not { } cardUid ||
            !HasComp<IdCardComponent>(cardUid))
        {
            state.Stage = StationOsStage.NeedId;
            if (string.IsNullOrEmpty(state.Notice))
                state.Notice = "Вставьте ID-карту.";
            return state;
        }

        var account = _net.GetOrCreateAccount(session.UserId);
        if (!string.IsNullOrWhiteSpace(pda.OwnerName))
            _net.SetAccountNickname(account, pda.OwnerName.Trim());

        state.Stage = StationOsStage.Desktop;
        FillDesktopState(state, session.UserId, account, uid, actor, true);
        return state;
    }

    private void FillDesktopState(
        StationOsUiState state,
        NetUserId userId,
        StationOsAccount account,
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
        state.BoundPdaCount = CountBoundPdas(userId);
        state.ActivityPoints = account.ActivityPoints;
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
        state.Ss15 = _net.GetSs15State(userId);
        state.Vehicles = BuildVehicleList(userId);
        state.HasIdCard = TryGetCardName(term, actor, isPda, out var cardName);
        state.IdCardName = cardName;
        state.Market = BuildMarketList();
        state.Deliveries = BuildDeliveryList(userId);
        state.NicknameCustom = account.CustomNickname;
        state.Clock = DateTime.Now.ToString("HH:mm");
    }

    private int CountBoundPdas(NetUserId userId)
    {
        var count = 0;
        var query = EntityQueryEnumerator<StationOsPdaComponent>();
        while (query.MoveNext(out _, out var pda))
        {
            if (pda.BoundUser == userId)
                count++;
        }

        return count;
    }

    private List<StationOsUserInfo> BuildOnlineUsers()
    {
        var result = new List<StationOsUserInfo>();
        foreach (var pair in _online.ToList())
        {
            var entry = pair.Value;
            if (!_players.TryGetSessionById(entry.UserId, out var session) || session == null)
            {
                _online.Remove(pair.Key);
                continue;
            }

            if (!Exists(entry.Terminal) || !_ui.IsUiOpen(entry.Terminal, StationOsUiKey.Key))
            {
                _online.Remove(pair.Key);
                continue;
            }

            var nick = _net.TryGetAccount(entry.UserId, out var acc) && !string.IsNullOrWhiteSpace(acc.Nickname)
                ? acc.Nickname
                : session.Name;

            var job = string.Empty;
            if (session.AttachedEntity is { } ent)
                job = GetJobTitle(ent, entry.Terminal, entry.IsPda);

            result.Add(new StationOsUserInfo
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
