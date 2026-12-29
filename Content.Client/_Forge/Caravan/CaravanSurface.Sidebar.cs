using System.Globalization;
using Content.Shared._Forge.Caravan;
using Robust.Client.Graphics;
using static Content.Shared._Forge.Caravan.CaravanRules;

namespace Content.Client._Forge.Caravan;

public sealed partial class CaravanSurface
{
    // A span collection expression emits an inline array helper that fails the client sandbox's IL checks.
    private readonly DrawVertexUV2DColor[] _resultVeil = new DrawVertexUV2DColor[8];
    private (TimeSpan Start, string Title, string? Winner)? _resultBanner;

    private static string ResultText(CaravanView view)
        => view.Winner == Tie ? L("tie") : view.Seat < 0 ? L("end") :
            view.Winner == view.Seat ? L("won") : L("lost");

    internal string? ResultNotice => PlayerResult is { } result
        ? $"{L("title")} — {ResultText(result)}"
        : null;

    private float ResultOpacity
    {
        get
        {
            if (_resultBanner is not { } banner || !_ready || _help || _detail >= 0)
                return 0;

            // Let the last draw settle, then reveal the final scores again without an extra click.
            const float delay = 0.35f;
            const float fade = 0.65f;
            const float hold = 2.25f;
            var elapsed = (float) (_time.RealTime - banner.Start).TotalSeconds - delay;
            return Ease(Math.Clamp(Math.Min(elapsed, 2 * fade + hold - elapsed) / fade, 0, 1));
        }
    }

    private void DrawResultBanner(DrawingHandleScreen handle)
    {
        var alpha = ResultOpacity;
        if (alpha <= 0 || _resultBanner is not { } banner)
            return;

        // Darken the score slips behind the lettering more than the hands at the edges.
        var table = Screen(Box(0, 0, BoardWidth, 620));
        var band = Screen(Box(0, 250, BoardWidth, 110));
        var shadow = Color.FromSrgb(Shadow);
        var edge = shadow.WithAlpha(0.45f * alpha);
        var center = shadow.WithAlpha(0.985f * alpha);
        _resultVeil[0] = new(table.TopLeft, edge);
        _resultVeil[1] = new(table.TopRight, edge);
        _resultVeil[2] = new(band.TopLeft, center);
        _resultVeil[3] = new(band.TopRight, center);
        _resultVeil[4] = new(band.BottomLeft, center);
        _resultVeil[5] = new(band.BottomRight, center);
        _resultVeil[6] = new(table.BottomLeft, edge);
        _resultVeil[7] = new(table.BottomRight, edge);
        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleStrip, Texture.White, _resultVeil);

        var y = banner.Winner == null ? 310 : 294;
        var rule = Amber.WithAlpha(0.7f * alpha);
        handle.DrawRect(Screen(Box(Middle - 115, y - 51, 86, 1)), rule);
        handle.DrawRect(Screen(Box(Middle + 29, y - 51, 86, 1)), rule);
        handle.DrawTextureRect(_cap, Screen(Box(Middle - 21, y - 80, 42, 59)), Color.White.WithAlpha(alpha));
        Caption(banner.Title, y, 42, Paper);
        if (banner.Winner != null)
            Caption(banner.Winner, y + 46, 28, Amber);

        void Caption(string text, int center, int size, Color color)
        {
            var box = Box(Middle - 310, center - 30, 620, 60);
            var tile = new Tile(box, color.WithAlpha(alpha), Text: text, Style: new TextStyle(_handwriting.Face, size));
            DrawText(handle, Screen(Box(box.Left + 1, box.Top + 2, box.Width, box.Height)),
                tile with { Tint = Ink.WithAlpha(alpha) });
            DrawText(handle, Screen(box), tile);
        }
    }

    private void Entry(int y, string text, TextStyle? style = null, Color? color = null)
    {
        foreach (var line in text.Split('\n'))
        {
            Print(Box(822, y, 156, 23), line, color ?? Graphite, style ?? _pencil);
            y += 21;
        }
    }

    private bool DrawCarving(int y, string key, Color tint, int x = 818)
    {
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        if (!_carvings.TryGetState($"{key}-{language}", out var carving))
            return false;

        _tiles.Add(new Tile(Box(x, y + 1, 164, 36), tint, carving.Frame0, HoverTint: Color.White));
        return true;
    }

    private void CarvedLabel(UIBox2 box, string key, Color color, TextStyle style)
    {
        if (!DrawCarving((int) box.Center.Y - 19, key, color, (int) box.Center.X - 82))
            Print(box, L(key), color, style, hover: Paper);
    }

    private void CarvedButton(UIBox2 box, string key, Action? click, bool closesWindow = false, TextStyle? style = null)
    {
        CarvedLabel(box, key, click == null ? Color.FromHex("#988f78") : Chalk, style ?? _label);
        if (click != null)
            _hits.Add(new Hit(box, click, ClosesWindow: closesWindow));
    }

    private void Sidebar()
    {
        CarvedButton(Box(815, 570, 170, 39), "exit", () => CloseRequested?.Invoke(), closesWindow: true);
        if (_flight is { } flight && (flight.Result.LastAction == CaravanAction.Discard || flight.Removed.Count > 0))
        {
            DiscardPanel(flight);
            return;
        }

        CarvedButton(Box(815, 522, 170, 39), "rules", () => _help = true);
        if (_view.Phase == CaravanPhase.Lobby)
        {
            Entry(46, L("observer"), _total);
            Entry(108, L("await-game"));
            return;
        }
        if (_view.Phase == CaravanPhase.Finished)
        {
            var result = ResultText(_view);
            var winner = _view.Winner == Tie ? null : Player(_view.Winner);
            // The final flight has finished and the table is visible, even if the rules were open.
            _resultBanner ??= (_time.RealTime, result, _view.Seat < 0 ? winner : null);
            Entry(46, result, _total);
            if (winner != null)
                Entry(72, winner, _handwriting);
            if (_view.Resigned)
                Entry(125, L("resigned"));
            else if (_view.LastSeat >= 0)
                RecentMove();
            if (!_view.SpectatorOnly)
                Button(Box(815, 311, 170, 39), "← " + L("again"), RequestView, Amber);
            return;
        }
        if (_resign)
        {
            Entry(59, L("resign-question"), _total);
            Button(Box(815, 294, 170, 39), L("resign"), () => Send(CaravanAction.Leave));
            Button(Box(815, 343, 170, 39), L("cancel"), Cancel, Amber);
            return;
        }
        if (_view.Seat >= 0)
        {
            CarvedButton(Box(815, 474, 170, 39), "resign", () =>
            {
                ResetChoice();
                _resign = true;
            });
        }
        if (_view.Paused)
        {
            Entry(59, L("pause"), _total);
            Entry(117, L("reconnect"));
            return;
        }

        var title = Opening
            ? $"{L("opening")}   {_view.MoveNumber + 1} / 6"
            : L("move") + "   " + (_view.MoveNumber + 1);
        Entry(42, title, _pencil, Oxide);
        var turn = MyTurn ? L("turn") : Player(_view.Turn);
        Entry(68, turn, _total);
        if (!MyTurn)
        {
            if (_view.LastSeat >= 0)
                RecentMove();
            if (_view.Seat < 0)
                Print(Box(815, 300, 170, 32), L("observer"), Muted, _label);
            return;
        }

        var discard = _mode == CaravanAction.Discard;
        var disband = _mode == CaravanAction.Disband;
        var confirm = discard ? _selected >= 0 : _lane >= 0;
        var error = discard && DiscardError(Selected) is { } key ? L(key) : _error;

        if (error != null)
            Entry(112, error, _pencil, Oxide);
        else if (_lane >= 0)
        {
            var next = Apply(_view.Rows, _mode, Selected, _lane, _target);
            Entry(108, Route(_lane), _handwriting);
            var score = Inspect(next[_lane]).Total;
            Entry(135, $"{_rows[_lane].Total}  →  {score}", _total, score > 26 ? Oxide : Graphite);
            if (Selected == Joker)
            {
                var removed = 0;
                for (var i = 0; i < 6; i++)
                    removed += _view.Rows[i].Length - next[i].Length;
                Entry(164, L("removed") + "  " + (removed + 1), _pencil, Oxide);
            }
        }
        else
            TurnHint();

        if (Moving)
            return;
        if (confirm && error == null)
            Button(Box(815, 272, 170, 39), L(Opening && discard ? "exchange" : "confirm"), () => Send(_mode), Amber);

        if (!Opening)
            Command(355, "E", "disband", Disband, disband);
        if (discard || disband || Selected != None)
            Command(394, "R", "cancel", Cancel);
        ToggleQuickPlay();
    }

    private void TurnHint()
    {
        switch (_mode)
        {
            case CaravanAction.Discard when _selected >= 0:
                Entry(127, Code(Selected), _total, Oxide);
                break;
            case CaravanAction.Discard:
                Entry(112, L(Opening ? "exchange-tip" : "discard-tip"));
                break;
            case CaravanAction.Disband:
                Entry(112, L("disband-tip"));
                break;
            case CaravanAction.Play when Opening:
                Entry(112, L("opening-tip"));
                Entry(162, L("free-tip"), _pencil, Oxide);
                break;
            case CaravanAction.Play when Selected != None:
                Entry(112, Effect(Selected));
                break;
            case CaravanAction.Play when _view.LastSeat >= 0:
                RecentMove();
                break;
            default:
                Entry(118, L("play-tip"));
                break;
        }
    }

    private void RecentMove()
    {
        Entry(114, _view.Seat < 0 ? Player(_view.LastSeat) : L("last-move"), _pencil, Oxide);
        Entry(144, LastAction(), _handwriting);
    }

    private string LastAction() => _view.LastAction switch
    {
        CaravanAction.Discard => L("discarded"),
        CaravanAction.Disband => "×  " + Route(_view.LastLane),
        _ => Code(_view.LastCard) + " → " + Route(_view.LastLane),
    };
}
