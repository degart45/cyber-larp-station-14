using System.Linq;
using System.Numerics;
using Content.Shared.RobustOS;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Maths;

namespace Content.Client.RobustOS;

public sealed partial class RobustOsWindow
{
    private Control BuildSteam(RobustOsUiState state)
    {
        var root = VBox(6);

        var top = HBox(6);
        top.AddChild(MakeButton("← Рабочий стол", () => OpenApp("desktop")));
        top.AddChild(MakeLabel("СтанцСтим", Color.FromHex("#9fd3ff"), false));
        top.AddChild(MakeButton("Магазин" + (_steamTab == "store" ? " *" : string.Empty), () =>
        {
            _steamTab = "store";
            RedrawDeferred();
        }));
        top.AddChild(MakeButton("Библиотека" + (_steamTab == "library" ? " *" : string.Empty), () =>
        {
            _steamTab = "library";
            RedrawDeferred();
        }));
        top.AddChild(MakeLabel($"Кредиты: {state.Money} кр.", null, false));
        root.AddChild(top);

        var scroll = new ScrollContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
            HScrollEnabled = false
        };
        var list = VBox(8);

        if (_steamTab == "store")
        {
            foreach (var game in state.Store)
            {
                var card = VBox(2);
                card.AddChild(MakeLabel($"{game.Title}   [{game.Tag}]", Color.FromHex("#ffe98a")));
                AddWrappedText(card, game.Description, 100);

                var row = HBox(6);
                var priceText = $"{game.Price} кр.";
                row.AddChild(MakeLabel(priceText, null, false));

                if (game.Owned)
                {
                    row.AddChild(MakeButton("В библиотеке", () => { }, true));
                    row.AddChild(MakeButton("Запустить", () => LaunchGame(game.Id)));
                }
                else
                {
                    row.AddChild(MakeButton(
                        $"Купить за {game.Price} кр.",
                        () => Send(RobustOsAction.BuyGame, game.Id)));
                }

                card.AddChild(row);
                list.AddChild(card);
            }
        }
        else
        {
            if (state.Library.Count == 0)
                list.AddChild(MakeLabel("Библиотека пуста. Купите игру в магазине."));

            foreach (var id in state.Library)
            {
                var game = state.Store.FirstOrDefault(g => g.Id == id);
                var title = game?.Title ?? id;

                var row = HBox(6);
                row.AddChild(MakeLabel(title, Color.FromHex("#9fd3ff")));
                row.AddChild(MakeButton("Запустить", () => LaunchGame(id)));
                list.AddChild(row);
            }
        }

        scroll.AddChild(list);
        root.AddChild(scroll);
        return root;
    }

    private Control BuildCars(RobustOsUiState state)
    {
        var root = VBox(4);

        var top = HBox(6);
        top.AddChild(MakeLabel("Автопарк — машины с ИИ", Color.FromHex("#9fd3ff"), false));
        top.AddChild(MakeLabel(
            state.HasIdCard ? "ID-карта вставлена" : "Вставьте ID-карту в КПК",
            state.HasIdCard ? Color.FromHex("#9be89b") : Color.FromHex("#ff9a8a"),
            false));
        root.AddChild(top);

        var scroll = new ScrollContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
            HScrollEnabled = false
        };
        var list = VBox(8);
        if (state.Vehicles.Count == 0)
            list.AddChild(MakeLabel("Машин с ИИ на станции нет."));

        foreach (var car in state.Vehicles)
        {
            var card = VBox(2);
            card.AddChild(MakeLabel(car.Name, Color.FromHex("#ffe98a")));

            var status = car.BoundToMe
                ? $"Привязана к вашей ID-карте ({car.BoundCardName})"
                : car.Bound
                    ? $"Привязана к другой ID-карте ({car.BoundCardName})"
                    : "Свободна";
            if (car.Active)
                status += " • ИИ активен";
            card.AddChild(MakeLabel(status));

            var row = HBox(6);
            var id = car.Id;
            if (!car.Bound)
            {
                row.AddChild(MakeButton("Привязать к ID-карте", () => Send(RobustOsAction.BindVehicle, id), !state.HasIdCard));
            }
            else if (car.BoundToMe)
            {
                row.AddChild(MakeButton(car.Active ? "Отключить ИИ" : "Активировать",
                    () => Send(RobustOsAction.ToggleVehicleAi, id), !state.HasIdCard));
                row.AddChild(MakeButton("Отвязать", () => Send(RobustOsAction.UnbindVehicle, id)));
            }

            card.AddChild(row);
            list.AddChild(card);
        }

        scroll.AddChild(list);
        root.AddChild(scroll);
        return root;
    }

    private Control BuildMarketplace(RobustOsUiState state)
    {
        var root = VBox(4);

        var top = HBox(6);
        top.AddChild(MakeButton("← Рабочий стол", () => OpenApp("desktop")));
        top.AddChild(MakeLabel("Маркетплейс — доставка дронами из космоса", Color.FromHex("#9fd3ff"), false));
        top.AddChild(MakeLabel($"Кредиты: {state.Money} кр.", Color.FromHex("#ffe98a"), false));
        top.AddChild(MakeLabel(
            string.IsNullOrEmpty(state.IdCardName) ? "Вставьте ID-карту" : $"ID доступа: {state.IdCardName}",
            string.IsNullOrEmpty(state.IdCardName) ? Color.FromHex("#ff9a8a") : Color.FromHex("#9be89b"),
            false));
        root.AddChild(top);
        root.AddChild(MakeLabel("Заказ привязывается к имени на ID-карте. Посылку вскроет только владелец этой карты.", null, false));

        if (state.Deliveries.Count > 0)
        {
            var deliveryBox = VBox(2);
            deliveryBox.AddChild(MakeLabel("Доставки", Color.FromHex("#ffe98a")));
            foreach (var delivery in state.Deliveries)
                AddWrappedText(deliveryBox, $"{delivery.ItemName} — {delivery.Status} (ID: {delivery.BuyerName})", 110);
            root.AddChild(deliveryBox);
        }

        var scroll = new ScrollContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
            HScrollEnabled = false
        };
        var list = VBox(8);

        foreach (var item in state.Market)
        {
            var card = VBox(2);
            card.AddChild(MakeLabel($"{item.Name}   [{item.Tag}]", Color.FromHex("#ffe98a")));
            AddWrappedText(card, item.Description, 100);

            var row = HBox(6);
            row.AddChild(MakeLabel($"{item.Price} кр.", null, false));
            row.AddChild(MakeButton($"Купить и заказать доставку", () => Send(RobustOsAction.BuyMarketItem, item.Id), !state.HasIdCard));
            card.AddChild(row);
            list.AddChild(card);
        }

        scroll.AddChild(list);
        root.AddChild(scroll);
        return root;
    }

    private Control BuildQuacker(RobustOsUiState state)
    {
        var root = VBox(4);

        var top = HBox(6);
        top.AddChild(MakeButton("← Рабочий стол", () => OpenApp("desktop")));
        top.AddChild(MakeLabel("Квакер", Color.FromHex("#9fd3ff"), false));
        root.AddChild(top);

        var columns = HBox(10);
        columns.VerticalExpand = true;

        // Round chat.
        var left = VBox(4);
        left.HorizontalExpand = true;
        left.VerticalExpand = true;
        left.AddChild(MakeLabel($"Общий чат раунда ({state.RoundChat.Count})", Color.FromHex("#ffe98a")));

        var chatScroll = new ScrollContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
            HScrollEnabled = false
        };
        var chatBox = VBox(2);
        if (state.RoundChat.Count == 0)
            chatBox.AddChild(MakeLabel("Сообщений пока нет."));
        foreach (var line in state.RoundChat)
        {
            AddWrappedText(chatBox, $"[{line.Time}] {line.Nick} {line.Job} {line.Device}: {line.Text}", 70);
        }
        chatScroll.AddChild(chatBox);
        left.AddChild(chatScroll);

        var chatRow = HBox(4);
        chatRow.AddChild(MakeLineEdit(_chatDraft, v => _chatDraft = v, "Сообщение в общий чат..."));
        chatRow.AddChild(MakeButton("Отправить", SendChat));
        left.AddChild(chatRow);
        columns.AddChild(left);

        // Online users and direct messages.
        var right = VBox(4);
        right.HorizontalExpand = true;
        right.MinSize = new Vector2(320, 0);
        right.AddChild(MakeLabel($"Онлайн ({state.OnlineUsers.Count})", Color.FromHex("#ffe98a")));

        foreach (var user in state.OnlineUsers)
        {
            var row = HBox(4);
            row.AddChild(MakeLabel($"{user.Device} {user.Nick} — {user.Job}"));
            if (user.Id != state.MyId)
            {
                var userId = user.Id;
                var nick = user.Nick;
                row.AddChild(MakeButton("ЛС", () =>
                {
                    _dmTargetId = userId;
                    _dmTargetNick = nick;
                    RedrawDeferred();
                }));
            }
            right.AddChild(row);
        }

        right.AddChild(MakeLabel("Личные сообщения", Color.FromHex("#ffe98a")));
        var dmScroll = new ScrollContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
            HScrollEnabled = false
        };
        var dmBox = VBox(2);
        if (state.DirectMessages.Count == 0)
            dmBox.AddChild(MakeLabel("Личных сообщений пока нет."));
        foreach (var dm in state.DirectMessages)
        {
            AddWrappedText(dmBox, $"[{dm.Time}] {dm.FromNick} → {dm.ToNick}: {dm.Text}", 52);
        }
        dmScroll.AddChild(dmBox);
        right.AddChild(dmScroll);

        if (!string.IsNullOrEmpty(_dmTargetId))
        {
            var targetRow = HBox(4);
            targetRow.AddChild(MakeLabel($"Кому: {_dmTargetNick}"));
            targetRow.AddChild(MakeButton("Сбросить", () =>
            {
                _dmTargetId = string.Empty;
                _dmTargetNick = string.Empty;
                RedrawDeferred();
            }));
            right.AddChild(targetRow);

            var dmRow = HBox(4);
            dmRow.AddChild(MakeLineEdit(_dmDraft, v => _dmDraft = v, "Личное сообщение..."));
            dmRow.AddChild(MakeButton("Отправить ЛС", SendDirect));
            right.AddChild(dmRow);
        }
        else
        {
            right.AddChild(MakeLabel("Выберите собеседника кнопкой «ЛС»."));
        }

        columns.AddChild(right);
        root.AddChild(columns);
        return root;
    }

    private Control BuildRediStation(RobustOsUiState state)
    {
        var root = VBox(4);

        var top = HBox(6);
        top.AddChild(MakeButton("← Рабочий стол", () => OpenApp("desktop")));
        top.AddChild(MakeLabel("РедиСтанция — форум", Color.FromHex("#9fd3ff"), false));
        root.AddChild(top);

        var createBox = VBox(2);
        createBox.AddChild(MakeLabel("Новый пост", Color.FromHex("#ffe98a")));
        createBox.AddChild(MakeLineEdit(_postTitleDraft, v => _postTitleDraft = v, "Заголовок"));
        createBox.AddChild(MakeLineEdit(_postTextDraft, v => _postTextDraft = v, "Текст поста"));
        createBox.AddChild(MakeButton("Опубликовать", () =>
        {
            var title = _postTitleDraft.Trim();
            var body = _postTextDraft.Trim();
            if (title.Length == 0 || body.Length == 0)
                return;

            _postTitleDraft = string.Empty;
            _postTextDraft = string.Empty;
            Send(RobustOsAction.CreatePost, argument: title, text: body);
        }));
        root.AddChild(createBox);

        var scroll = new ScrollContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
            HScrollEnabled = false
        };
        var feed = VBox(8);
        if (state.Posts.Count == 0)
            feed.AddChild(MakeLabel("Постов пока нет. Напишите первый!"));

        foreach (var post in state.Posts)
        {
            var card = VBox(2);
            card.AddChild(MakeLabel($"{post.Title}   ({post.AuthorNick}, {post.Time})", Color.FromHex("#ffe98a")));
            AddWrappedText(card, post.Text, 105);

            var postId = post.Id;
            var voteText = post.Voted ? $"♥ {post.Upvotes} (ваш лайк)" : $"♥ {post.Upvotes}";
            card.AddChild(MakeButton(voteText, () => Send(RobustOsAction.UpvotePost, value: postId)));

            foreach (var comment in post.Comments)
            {
                AddWrappedText(card, $"  • {comment.AuthorNick} ({comment.Time}): {comment.Text}", 100, Color.FromHex("#c9d6e3"));
            }

            var commentRow = HBox(4);
            _commentDrafts.TryGetValue(postId, out var draft);
            commentRow.AddChild(MakeLineEdit(draft ?? string.Empty, v => _commentDrafts[postId] = v, "Комментарий..."));
            commentRow.AddChild(MakeButton("Ответить", () =>
            {
                _commentDrafts.TryGetValue(postId, out var commentText);
                commentText = (commentText ?? string.Empty).Trim();
                if (commentText.Length == 0)
                    return;

                _commentDrafts.Remove(postId);
                Send(RobustOsAction.AddComment, value: postId, text: commentText);
            }));
            card.AddChild(commentRow);

            feed.AddChild(card);
        }

        scroll.AddChild(feed);
        root.AddChild(scroll);
        return root;
    }

    private Control BuildSs15(RobustOsUiState state)
    {
        var root = VBox(4);

        var top = HBox(6);
        top.AddChild(MakeButton("← Рабочий стол", () => OpenApp("desktop")));
        top.AddChild(MakeButton("← СтанцСтим", () => OpenApp("steam")));
        top.AddChild(MakeLabel("Space Station 15 — Ранний доступ", Color.FromHex("#9fd3ff"), false));
        root.AddChild(top);

        if (!state.Library.Contains("ss15"))
        {
            root.AddChild(MakeLabel("Игра не установлена. Купите её в «СтанцСтиме»."));
            return root;
        }

        root.AddChild(MakeLabel($"Пережито раундов: {state.Ss15.Rounds}   |   Лучший результат: {state.MySs15Rounds}", Color.FromHex("#ffe98a")));
        if (!state.Ss15.Running && state.Ss15.Rounds > 0)
            root.AddChild(MakeLabel("Прошлый раунд окончен. Выберите действие, чтобы начать новый.", Color.FromHex("#ff9a8a")));

        var actions = HBox(6);
        actions.AddChild(MakeButton("Починить сингулярность", () => Send(RobustOsAction.Ss15Action, "repair")));
        actions.AddChild(MakeButton("Украсть диски у капитана", () => Send(RobustOsAction.Ss15Action, "steal")));
        actions.AddChild(MakeButton("Поскользнуться на банане", () => Send(RobustOsAction.Ss15Action, "banana")));
        root.AddChild(actions);

        var columns = HBox(12);
        columns.VerticalExpand = true;

        var logScroll = new ScrollContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
            HScrollEnabled = false
        };
        var logBox = VBox(2);
        if (string.IsNullOrEmpty(state.Ss15.Log))
            logBox.AddChild(MakeLabel("Журнал выживания пуст."));
        else
            AddWrappedText(logBox, state.Ss15.Log, 70);
        logScroll.AddChild(logBox);
        columns.AddChild(logScroll);

        var scores = VBox(2);
        scores.MinSize = new Vector2(260, 0);
        scores.AddChild(MakeLabel("Таблица рекордов", Color.FromHex("#ffe98a")));
        AddScoreList(scores, state.Ss15Scores, "раундов");
        columns.AddChild(scores);

        root.AddChild(columns);
        return root;
    }

    private Control BuildClicker(RobustOsUiState state)
    {
        var root = VBox(4);

        var top = HBox(6);
        top.AddChild(MakeButton("← Рабочий стол", () => OpenApp("desktop")));
        top.AddChild(MakeButton("← СтанцСтим", () => OpenApp("steam")));
        top.AddChild(MakeLabel("Кликер клоуна", Color.FromHex("#9fd3ff"), false));
        root.AddChild(top);

        if (!state.Library.Contains("clicker"))
        {
            root.AddChild(MakeLabel("Игра не установлена. Купите её в «СтанцСтиме»."));
            return root;
        }

        root.AddChild(MakeLabel($"Лучший рекорд: {state.MyClickerBest}", Color.FromHex("#ffe98a")));

        var columns = HBox(12);
        columns.VerticalExpand = true;

        var left = VBox(6);
        left.HorizontalExpand = true;
        left.VerticalExpand = true;

        var scoreLabel = MakeLabel($"HONK: {_clickerScore}", Color.FromHex("#ffe98a"));
        left.AddChild(scoreLabel);
        left.AddChild(MakeButton("КЛИК ПО КЛОУНУ (HONK!)", () =>
        {
            _clickerScore++;
            scoreLabel.Text = $"HONK: {_clickerScore}";
            if (_clickerScore % 10 == 0)
                Send(RobustOsAction.SubmitClicker, value: _clickerScore);
        }));

        var row = HBox(6);
        row.AddChild(MakeButton("Сохранить рекорд", () => Send(RobustOsAction.SubmitClicker, value: _clickerScore)));
        row.AddChild(MakeButton("Сбросить счёт", () =>
        {
            _clickerScore = 0;
            scoreLabel.Text = "HONK: 0";
        }));
        left.AddChild(row);
        columns.AddChild(left);

        var right = VBox(2);
        right.MinSize = new Vector2(260, 0);
        right.AddChild(MakeLabel("Глобальная таблица рекордов", Color.FromHex("#ffe98a")));
        AddScoreList(right, state.ClickerScores, "HONK");
        columns.AddChild(right);

        root.AddChild(columns);
        return root;
    }

    private Control BuildPdaTab(RobustOsUiState state)
    {
        var root = VBox(6);

        var top = HBox(6);
        top.AddChild(MakeButton("← Рабочий стол", () => OpenApp("desktop")));
        top.AddChild(MakeLabel("КПК Robust#OS", Color.FromHex("#9fd3ff"), false));
        root.AddChild(top);

        root.AddChild(MakeLabel($"ID-карта: {(state.HasIdCard ? state.IdCardName : "не вставлена")}", Color.FromHex("#ffe98a"), false));
        root.AddChild(MakeLabel($"Тип аккаунта: {(state.RoundAccount ? "на 1 раунд" : "персонажа")}", Color.FromHex("#ffe98a"), false));

        var nickBox = VBox(2);
        nickBox.AddChild(MakeLabel($"Никнейм: {state.Nickname} {(state.NicknameCustom ? "(уникальный)" : "(по умолчанию)")}", Color.FromHex("#ffe98a")));
        var nickRow = HBox(6);
        nickRow.AddChild(MakeLineEdit(string.IsNullOrEmpty(_nickDraft) ? state.Nickname : _nickDraft, v => _nickDraft = v, "Уникальный никнейм (2–16 символов)"));
        nickRow.AddChild(MakeButton("Сохранить никнейм", () =>
        {
            var nick = _nickDraft.Trim();
            if (nick.Length == 0)
                return;
            Send(RobustOsAction.SetNickname, text: nick);
        }));
        nickBox.AddChild(nickRow);
        root.AddChild(nickBox);

        var pinBox = VBox(2);
        pinBox.AddChild(MakeLabel($"PIN-код: {(state.PinSet ? "задан" : "не задан")}", Color.FromHex("#ffe98a")));
        if (state.PinSet)
        {
            pinBox.AddChild(MakeLabel("PIN-код уже выбран. Изменить его нельзя.", Color.FromHex("#c9d6e3"), false));
        }
        else
        {
            var pinRow = HBox(6);
            pinRow.AddChild(MakeLineEdit(_pinDraft, v => _pinDraft = v, "PIN-код (4 цифры)"));
            pinRow.AddChild(MakeButton("Задать PIN", () =>
            {
                var pin = _pinDraft.Trim();
                if (pin.Length != 4 || pin.Any(c => !char.IsDigit(c)))
                    return;
                _pinDraft = string.Empty;
                Send(RobustOsAction.SetPin, argument: pin);
            }));
            pinBox.AddChild(pinRow);
        }
        root.AddChild(pinBox);

        return root;
    }

    private Control BuildBank(RobustOsUiState state)
    {
        var root = VBox(6);

        var top = HBox(6);
        top.AddChild(MakeButton("← Рабочий стол", () => OpenApp("desktop")));
        top.AddChild(MakeLabel("Банк Robust#OS", Color.FromHex("#9fd3ff"), false));
        top.AddChild(MakeLabel($"Баланс: {state.Money} кр.", Color.FromHex("#ffe98a"), false));
        root.AddChild(top);

        root.AddChild(MakeLabel($"Должность: {(string.IsNullOrEmpty(state.JobTitle) ? "—" : state.JobTitle)}   |   Отдел: {state.DepartmentName}", null, false));

        var transferBox = VBox(2);
        transferBox.AddChild(MakeLabel("Перевод игроку", Color.FromHex("#ffe98a")));
        var transferRow = HBox(6);
        transferRow.AddChild(MakeLineEdit(_transferNickDraft, v => _transferNickDraft = v, "Никнейм получателя"));
        transferRow.AddChild(MakeLineEdit(_transferAmountDraft, v => _transferAmountDraft = v, "Сумма, кр."));
        transferRow.AddChild(MakeButton("Перевести", () =>
        {
            var nick = _transferNickDraft.Trim();
            if (nick.Length == 0 || !int.TryParse(_transferAmountDraft.Trim(), out var amount) || amount <= 0)
                return;
            _transferNickDraft = string.Empty;
            _transferAmountDraft = string.Empty;
            Send(RobustOsAction.TransferMoney, argument: nick, value: amount);
        }));
        transferBox.AddChild(transferRow);
        root.AddChild(transferBox);

        root.AddChild(MakeLabel("Онлайн-игроки", Color.FromHex("#ffe98a")));
        var scroll = new ScrollContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
            HScrollEnabled = false
        };
        var list = VBox(2);
        if (state.OnlineUsers.Count == 0)
            list.AddChild(MakeLabel("Онлайн-игроков нет."));
        foreach (var user in state.OnlineUsers)
        {
            if (user.Id == state.MyId)
                continue;
            var nick = user.Nick;
            var row = HBox(6);
            row.AddChild(MakeLabel($"{user.Nick} — {user.Job}"));
            row.AddChild(MakeButton("Получатель", () =>
            {
                _transferNickDraft = nick;
                RedrawDeferred();
            }));
            list.AddChild(row);
        }
        scroll.AddChild(list);
        root.AddChild(scroll);
        return root;
    }

    private Control BuildCoin(RobustOsUiState state)
    {
        var root = VBox(6);

        var top = HBox(6);
        top.AddChild(MakeButton("← Рабочий стол", () => OpenApp("desktop")));
        top.AddChild(MakeButton("← СтанцСтим", () => OpenApp("steam")));
        top.AddChild(MakeLabel("Орёл или решка", Color.FromHex("#9fd3ff"), false));
        root.AddChild(top);

        if (!state.Library.Contains("coin"))
        {
            root.AddChild(MakeLabel("Игра не установлена. Купите её в «СтанцСтиме»."));
            return root;
        }

        root.AddChild(MakeLabel($"Текущая серия: {state.CoinStreak}   |   Лучшая серия: {state.MyCoinBest}", Color.FromHex("#ffe98a")));
        var actions = HBox(6);
        actions.AddChild(MakeButton("Орёл", () => Send(RobustOsAction.SubmitCoin, "heads")));
        actions.AddChild(MakeButton("Решка", () => Send(RobustOsAction.SubmitCoin, "tails")));
        root.AddChild(actions);
        if (!string.IsNullOrEmpty(state.CoinLog))
            AddWrappedText(root, state.CoinLog, 90);

        var scores = VBox(2);
        scores.AddChild(MakeLabel("Лучшие серии", Color.FromHex("#ffe98a")));
        AddScoreList(scores, state.CoinScores, "побед подряд");
        root.AddChild(scores);
        return root;
    }

    private Control BuildGuess(RobustOsUiState state)
    {
        var root = VBox(6);

        var top = HBox(6);
        top.AddChild(MakeButton("← Рабочий стол", () => OpenApp("desktop")));
        top.AddChild(MakeButton("← СтанцСтим", () => OpenApp("steam")));
        top.AddChild(MakeLabel("Угадай число", Color.FromHex("#9fd3ff"), false));
        root.AddChild(top);

        if (!state.Library.Contains("guess"))
        {
            root.AddChild(MakeLabel("Игра не установлена. Купите её в «СтанцСтиме»."));
            return root;
        }

        root.AddChild(MakeLabel($"Лучший результат: {(state.MyGuessBest > 0 ? $"{state.MyGuessBest} попыток" : "—")}", Color.FromHex("#ffe98a")));
        root.AddChild(MakeLabel("Сервер загадал число от 1 до 100. Введите догадку."));

        var row = HBox(6);
        row.AddChild(MakeLineEdit(_guessDraft, v => _guessDraft = v, "Число от 1 до 100"));
        row.AddChild(MakeButton("Проверить", () =>
        {
            var guess = _guessDraft.Trim();
            if (guess.Length == 0)
                return;
            _guessDraft = string.Empty;
            Send(RobustOsAction.SubmitGuess, guess);
        }));
        root.AddChild(row);

        if (!string.IsNullOrEmpty(state.GuessLog))
            AddWrappedText(root, state.GuessLog, 90);

        var scores = VBox(2);
        scores.AddChild(MakeLabel("Лучшие результаты", Color.FromHex("#ffe98a")));
        AddScoreList(scores, state.GuessScores, "попыток");
        root.AddChild(scores);
        return root;
    }
}
