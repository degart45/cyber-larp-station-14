using System.Numerics;
using Content.Shared.StationOS;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Maths;

namespace Content.Client.StationOS;

public sealed partial class StationOsWindow
{
    private const int MineSize = 9;
    private const int MineCount = 10;

    private bool[,] _mines = new bool[MineSize, MineSize];
    private int[,] _adjacent = new int[MineSize, MineSize];
    private bool[,] _revealed = new bool[MineSize, MineSize];
    private bool[,] _flagged = new bool[MineSize, MineSize];
    private bool _mineStarted;
    private bool _mineOver;
    private bool _mineFlagMode;
    private bool _mineSubmitted;
    private DateTime _mineStartTime;
    private string _mineStatus = "Нажмите на клетку, чтобы начать.";

    private GridContainer? _mineGrid;
    private Button[,]? _mineButtons;

    private void InitMinesweeper()
    {
        ResetMinesweeper();
    }

    private void ResetMinesweeper()
    {
        _mines = new bool[MineSize, MineSize];
        _adjacent = new int[MineSize, MineSize];
        _revealed = new bool[MineSize, MineSize];
        _flagged = new bool[MineSize, MineSize];
        _mineStarted = false;
        _mineOver = false;
        _mineSubmitted = false;
        _mineStatus = "Нажмите на клетку, чтобы начать.";
        UpdateMineButtons();
    }

    private Control BuildMinesweeper(StationOsUiState state)
    {
        var root = VBox(4);

        var top = HBox(6);
        top.AddChild(MakeButton("← Рабочий стол", () => OpenApp("desktop")));
        top.AddChild(MakeButton("← СтанцСтим", () => OpenApp("steam")));
        top.AddChild(MakeLabel("Сапёр", Color.FromHex("#9fd3ff"), false));
        root.AddChild(top);

        if (!state.Library.Contains("minesweeper"))
        {
            root.AddChild(MakeLabel("Игра не установлена. Купите её в «СтанцСтиме»."));
            return root;
        }

        root.AddChild(MakeLabel($"Лучшее время: {state.MyMinesweeperBest} сек", Color.FromHex("#ffe98a")));

        var columns = HBox(12);
        columns.VerticalExpand = true;

        var left = VBox(4);
        left.AddChild(MakeLabel(_mineStatus));

        _mineGrid = new GridContainer { Columns = MineSize };
        _mineButtons = null;
        BuildMineButtons();
        left.AddChild(_mineGrid);

        var controls = HBox(6);
        controls.AddChild(MakeButton("Новая игра", () =>
        {
            ResetMinesweeper();
            BuildMineButtons();
        }));
        controls.AddChild(MakeButton(_mineFlagMode ? "Флажок: ВКЛ" : "Флажок: ВЫКЛ", () =>
        {
            _mineFlagMode = !_mineFlagMode;
            RedrawDeferred();
        }));
        left.AddChild(controls);
        columns.AddChild(left);

        var right = VBox(2);
        right.MinSize = new Vector2(260, 0);
        right.AddChild(MakeLabel("Таблица рекордов", Color.FromHex("#ffe98a")));
        AddScoreList(right, state.MinesweeperScores, "сек");
        columns.AddChild(right);

        root.AddChild(columns);
        return root;
    }

    private void BuildMineButtons()
    {
        if (_mineGrid == null)
            return;

        _mineGrid.RemoveAllChildren();
        _mineButtons = new Button[MineSize, MineSize];

        for (var y = 0; y < MineSize; y++)
        {
            for (var x = 0; x < MineSize; x++)
            {
                var cx = x;
                var cy = y;
                var button = new Button
                {
                    MinSize = new Vector2(28, 28),
                    ClipText = true
                };
                button.OnPressed += _ => OnMineCellPressed(cx, cy);
                _mineButtons[x, y] = button;
                _mineGrid.AddChild(button);
            }
        }

        UpdateMineButtons();
    }

    private void OnMineCellPressed(int x, int y)
    {
        if (_mineOver)
            return;

        if (_mineFlagMode)
        {
            if (!_revealed[x, y])
            {
                _flagged[x, y] = !_flagged[x, y];
                UpdateMineButtons();
            }
            return;
        }

        if (_revealed[x, y] || _flagged[x, y])
            return;

        if (!_mineStarted)
        {
            PlaceMines(x, y);
            _mineStarted = true;
            _mineStartTime = DateTime.UtcNow;
        }

        _revealed[x, y] = true;

        if (_mines[x, y])
        {
            _mineOver = true;
            _mineStatus = "Бум! Вы подорвались на мине. Нажмите «Новая игра».";
            for (var my = 0; my < MineSize; my++)
            {
                for (var mx = 0; mx < MineSize; mx++)
                {
                    if (_mines[mx, my])
                        _revealed[mx, my] = true;
                }
            }
            UpdateMineButtons();
            return;
        }

        FloodReveal(x, y);
        CheckMineWin();
        UpdateMineButtons();
    }

    private void PlaceMines(int safeX, int safeY)
    {
        var placed = 0;
        while (placed < MineCount)
        {
            var x = Random.Shared.Next(MineSize);
            var y = Random.Shared.Next(MineSize);

            if (_mines[x, y] || (x == safeX && y == safeY))
                continue;

            _mines[x, y] = true;
            placed++;
        }

        for (var y = 0; y < MineSize; y++)
        {
            for (var x = 0; x < MineSize; x++)
            {
                if (_mines[x, y])
                    continue;

                var count = 0;
                for (var dy = -1; dy <= 1; dy++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0)
                            continue;
                        var nx = x + dx;
                        var ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= MineSize || ny >= MineSize)
                            continue;
                        if (_mines[nx, ny])
                            count++;
                    }
                }
                _adjacent[x, y] = count;
            }
        }
    }

    private void FloodReveal(int startX, int startY)
    {
        var queue = new Queue<(int X, int Y)>();
        queue.Enqueue((startX, startY));

        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            if (_adjacent[x, y] != 0)
                continue;

            for (var dy = -1; dy <= 1; dy++)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0)
                        continue;
                    var nx = x + dx;
                    var ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= MineSize || ny >= MineSize)
                        continue;
                    if (_revealed[nx, ny] || _flagged[nx, ny] || _mines[nx, ny])
                        continue;

                    _revealed[nx, ny] = true;
                    if (_adjacent[nx, ny] == 0)
                        queue.Enqueue((nx, ny));
                }
            }
        }
    }

    private void CheckMineWin()
    {
        var revealedCount = 0;
        for (var y = 0; y < MineSize; y++)
        {
            for (var x = 0; x < MineSize; x++)
            {
                if (_revealed[x, y])
                    revealedCount++;
            }
        }

        if (revealedCount != MineSize * MineSize - MineCount)
            return;

        _mineOver = true;
        var seconds = Math.Max(1, (int) (DateTime.UtcNow - _mineStartTime).TotalSeconds);
        _mineStatus = $"Победа! Время: {seconds} сек.";

        if (!_mineSubmitted)
        {
            _mineSubmitted = true;
            Send(StationOsAction.SubmitMinesweeper, value: seconds);
        }
    }

    private void UpdateMineButtons()
    {
        if (_mineButtons == null)
            return;

        for (var y = 0; y < MineSize; y++)
        {
            for (var x = 0; x < MineSize; x++)
            {
                var button = _mineButtons[x, y];
                if (button == null)
                    continue;

                if (_revealed[x, y])
                {
                    if (_mines[x, y])
                    {
                        button.Text = "*";
                        button.Modulate = Color.FromHex("#ff7a6b");
                    }
                    else
                    {
                        var adjacent = _adjacent[x, y];
                        button.Text = adjacent == 0 ? string.Empty : adjacent.ToString();
                        button.Modulate = adjacent switch
                        {
                            1 => Color.FromHex("#9fd3ff"),
                            2 => Color.FromHex("#9be89b"),
                            3 => Color.FromHex("#ffcf7a"),
                            _ => Color.FromHex("#ff9a8a")
                        };
                    }
                    button.Disabled = true;
                }
                else
                {
                    button.Text = _flagged[x, y] ? "F" : string.Empty;
                    button.Modulate = _flagged[x, y] ? Color.FromHex("#ffe98a") : Color.White;
                    button.Disabled = _mineOver;
                }
            }
        }
    }
}
