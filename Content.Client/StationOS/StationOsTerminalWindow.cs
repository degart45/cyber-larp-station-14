using System.Numerics;
using Content.Shared.StationOS;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Maths;

namespace Content.Client.StationOS;

public sealed class StationOsTerminalWindow : DefaultWindow
{
    public event Action<StationOsTerminalAction, string, string, int>? OnSend;

    private StationOsTerminalState? _state;
    private string _pinDraft = string.Empty;
    private string _amountDraft = string.Empty;

    public StationOsTerminalWindow()
    {
        MinSize = new Vector2(460, 420);
        SetSize = new Vector2(460, 420);
        Title = "Терминал";
    }

    public void UpdateState(StationOsTerminalState state)
    {
        _state = state;
        Title = state.Title;
        ContentsContainer.RemoveAllChildren();
        Build(state);
    }

    private void Build(StationOsTerminalState state)
    {
        var root = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 6,
            HorizontalExpand = true,
            VerticalExpand = true
        };

        root.AddChild(new Label { Text = state.Title, Modulate = Color.FromHex("#9fd3ff") });
        if (!string.IsNullOrEmpty(state.DepartmentName))
            root.AddChild(new Label { Text = $"Отдел: {state.DepartmentName}" });
        root.AddChild(new Label { Text = state.HasCard ? $"ID-карта: {state.CardName}" : "ID-карта не приложена" });
        root.AddChild(new Label { Text = $"Ваш баланс: {state.Balance} кр.", Modulate = Color.FromHex("#ffe98a") });
        root.AddChild(new Label { Text = $"Фонд СБ: {state.DepartmentBalance} кр." });
        if (state.Kind == StationOsTerminalKind.Atm)
            root.AddChild(new Label { Text = $"Внесено наличных (ожидает перевода): {state.Pending} кр." });

        if (!string.IsNullOrEmpty(state.Notice))
        {
            var notice = new Label { Text = state.Notice, Modulate = Color.FromHex("#ffd966") };
            root.AddChild(notice);
        }

        var pinRow = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 6 };
        pinRow.AddChild(new LineEdit
        {
            Text = _pinDraft,
            PlaceHolder = "PIN-код (4 цифры)",
            HorizontalExpand = true
        });
        var pinEdit = (LineEdit) pinRow.GetChild(0);
        pinEdit.OnTextChanged += _ => _pinDraft = pinEdit.Text;
        root.AddChild(pinRow);

        if (state.Kind == StationOsTerminalKind.Atm)
        {
            root.AddChild(new Label
            {
                Text = "Пополнение: вставьте наличные в банкомат и скажите «перевести».\nСнятие: приложите ID-карту, введите PIN и сумму.",
                Modulate = Color.FromHex("#c9d6e3")
            });

            var withdrawRow = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 6 };
            var amountEdit = new LineEdit
            {
                Text = _amountDraft,
                PlaceHolder = "Сумма снятия, кр.",
                HorizontalExpand = true
            };
            amountEdit.OnTextChanged += _ => _amountDraft = amountEdit.Text;
            withdrawRow.AddChild(amountEdit);
            var withdrawButton = new Button { Text = "Снять наличные" };
            withdrawButton.OnPressed += _ =>
            {
                if (!int.TryParse(_amountDraft.Trim(), out var amount) || amount <= 0)
                    return;
                OnSend?.Invoke(StationOsTerminalAction.Withdraw, string.Empty, _pinDraft, amount);
            };
            withdrawRow.AddChild(withdrawButton);
            root.AddChild(withdrawRow);
        }
        else
        {
            root.AddChild(new Label
            {
                Text = "Оплата штрафов и услуг. Приложите ID-карту и введите PIN.\nДеньги поступают на баланс отдела СБ.",
                Modulate = Color.FromHex("#c9d6e3")
            });

            var scroll = new ScrollContainer
            {
                VerticalExpand = true,
                HorizontalExpand = true,
                HScrollEnabled = false
            };
            var list = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Vertical,
                SeparationOverride = 6,
                HorizontalExpand = true
            };
            foreach (var option in state.Options)
            {
                var card = new BoxContainer
                {
                    Orientation = BoxContainer.LayoutOrientation.Vertical,
                    SeparationOverride = 2,
                    HorizontalExpand = true
                };
                card.AddChild(new Label { Text = $"{option.Name} — {option.Price} кр.", Modulate = Color.FromHex("#ffe98a") });
                card.AddChild(new Label { Text = option.Description, Modulate = Color.FromHex("#c9d6e3") });
                var optionId = option.Id;
                var payButton = new Button { Text = $"Оплатить {option.Price} кр." };
                payButton.OnPressed += _ => OnSend?.Invoke(StationOsTerminalAction.PayOption, optionId, _pinDraft, 0);
                card.AddChild(payButton);
                list.AddChild(card);
            }
            scroll.AddChild(list);
            root.AddChild(scroll);
        }

        ContentsContainer.AddChild(root);
    }
}
