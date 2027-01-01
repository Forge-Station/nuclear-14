using System.Numerics;
using Content.Client.Resources;
using Content.Client.Stylesheets;
using Content.Shared._Forge.Caravan;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using static Content.Shared._Forge.Caravan.CaravanRules;

namespace Content.Client._Forge.Caravan;

/// <summary>
/// A single scalable play surface. Card positions, text and hit regions are built only when the
/// view or selection changes. Hover, previews and movement never send a UI message.
/// </summary>
public sealed partial class CaravanSurface : Control
{
    [Dependency] private IResourceCache _cache = default!;
    [Dependency] private IInputManager _input = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IGameTiming _time = default!;

    private static readonly Color Graphite = Color.FromHex("#3b342c");
    private static readonly Color Oxide = Color.FromHex("#763929");
    private static readonly Color Chalk = Color.FromHex("#ddcaac");
    private static readonly Color Ink = Color.FromHex("#201b16");
    private static readonly Color Paper = Color.FromHex("#f0e5cf");
    private static readonly Color Amber = Color.FromHex("#efc17d");
    private static readonly Color Selection = Color.FromHex("#efc17da6");
    private static readonly Color Brass = Color.FromHex("#977448");
    private static readonly Color Muted = Color.FromHex("#c3b292");
    private static readonly Color Mint = Color.FromHex("#92d9b2");
    private static readonly Color Red = Color.FromHex("#f49d84");
    private static readonly Color Shadow = Color.FromHex("#110e0ac9");
    private static readonly Color Copper = Color.FromHex("#795536");
    private static readonly Color Wash = Color.FromHex("#211c17dd");
    private static readonly string[] Suits = ["♠", "♥", "♣", "♦"];
    private static readonly string[] SuitNames = ["spades", "hearts", "clubs", "diamonds"];
    private const byte Back = Joker + 1;
    private readonly Texture[] _cards = new Texture[Back + 1];
    private readonly Texture[] _stackDigits = new Texture[10];
    private readonly RSI _backgrounds;
    private readonly RSI _panels;
    private readonly RSI _carvings;
    private readonly RSI _marks;
    private readonly Texture _cap;
    private readonly Texture _shade;
    private readonly Texture _outline;
    private readonly Texture _paper;

    private readonly record struct TextStyle(Font Face, int Pixels);
    private readonly TextStyle _small;
    private readonly TextStyle _heading;
    private readonly TextStyle _guideTitle;
    private readonly TextStyle _guideText;
    private readonly TextStyle _symbol;
    private readonly TextStyle _pencil;
    private readonly TextStyle _handwriting;
    private readonly TextStyle _total;
    private readonly TextStyle _label;
    private readonly List<Tile> _tiles = new();
    private readonly List<Hit> _hits = new();
    private readonly HashSet<Keyboard.Key> _shortcuts = new();

    private CaravanView _view = new();
    private ulong _draft;
    private bool _ready;
    private TimeSpan? _retryAt;
    private bool _help;
    private bool _fast;
    private bool _resign;
    private int _selected = -1;
    private int _lane = -1;
    private int _target;
    private CaravanAction _mode = CaravanAction.Play;
    private string? _error;
    private Vector2 _pointer = new(-1, -1);

    private readonly record struct Tile(UIBox2 Box, Color Tint, Texture? Image = null,
        string? Text = null, TextStyle Style = default, int Align = 0, float Tilt = 0, byte Card = None,
        Color? Edge = null, Motion? Motion = null, Color? HoverTint = null, int Lane = -1, int Target = -1);
    private readonly record struct Hit(UIBox2 Box, Action? Click = null, int Hand = -1, int Lane = -1,
        int Target = -1, bool Area = false, float Tilt = 0, bool ClosesWindow = false, byte Preview = None,
        bool DiscardPile = false, ulong ToggleMask = 0);
    private bool EditingDeck => _view.Phase == CaravanPhase.Lobby && !_view.SpectatorOnly;
    private bool Opening => _view.Phase == CaravanPhase.Opening;
    private bool MyTurn => (Opening || _view.Phase == CaravanPhase.Playing) &&
        _view.Seat >= 0 && _view.Turn == _view.Seat && !_view.Paused;
    private int South => _view.Seat == 1 ? 1 : 0;
    private byte Selected => _selected < 0 ? None : _view.Hand[_selected];

    public event Action<CaravanRequest>? Requested;
    internal event Action? CloseRequested;

    public CaravanSurface()
    {
        IoCManager.InjectDependencies(this);
        TooltipSupplier = _ => StackTooltip();
        var regular = _cache.NotoStack(size: 12, display: true);
        var medium = new StackedFont(_cache.GetFont("/Fonts/_Forge/Oswald/Oswald-Medium.ttf", 12), regular);
        var hand = new StackedFont(_cache.GetFont("/Fonts/_Forge/Pangolin/Pangolin-Regular.ttf", 12), regular);
        var label = new StackedFont(_cache.GetFont("/Fonts/_Forge/GolosText/GolosText.ttf", 12), regular);
        _pencil = new TextStyle(hand, 16);
        _handwriting = new TextStyle(hand, 18);
        _total = new TextStyle(hand, 22);
        _label = new TextStyle(label, 17);
        _small = new TextStyle(regular, 16);
        _heading = new TextStyle(medium, 22);
        _guideTitle = new TextStyle(hand, 28);
        _guideText = new TextStyle(label, 18);
        _symbol = new TextStyle(_cache.NotoStack("Bold", 12), 26);
        var root = new ResPath("/Textures/_Forge/Interface/Caravan");
        RSI Load(string name) => _cache.GetResource<RSIResource>(root / name).RSI;

        _backgrounds = Load("table.rsi");
        _panels = Load("panel.rsi");
        _carvings = Load("carvings.rsi");
        _marks = Load("marks.rsi");
        var index = Load("index.rsi");
        _cap = index["cap"].Frame0;
        _paper = index["paper"].Frame0;
        var edges = Load("edges.rsi");
        _shade = edges["shade"].Frame0;
        _outline = edges["outline"].Frame0;
        var digits = Load("digits.rsi");
        for (var i = 0; i < _stackDigits.Length; i++)
            _stackDigits[i] = digits[i.ToString()].Frame0;
        var cards = Load("cards.rsi");
        for (byte i = 0; i < Joker; i++)
            _cards[i] = cards[$"{RankName(i)}_of_{SuitNames[Suit(i)]}"].Frame0;
        _cards[Joker] = cards["joker"].Frame0;
        _cards[Back] = cards["back"].Frame0;
        _retryAt = _time.RealTime + TimeSpan.FromSeconds(2);
        Rebuild();
    }

    private static string L(string key) => Loc.GetString("caravan-" + key);
    private static string RankName(byte card) => Rank(card) switch
    {
        1 => "ace",
        11 => "jack",
        12 => "queen",
        13 => "king",
        14 => "joker",
        var rank => rank.ToString(),
    };

    private static string Effect(byte card) => L(Rank(card) is >= 2 and <= 10 ? "number-tip" : RankName(card) + "-tip");
    private static string Code(byte c) => c == Joker ? "★" : Ranks[c % 13] + Suits[Suit(c)];
    private static UIBox2 Box(float x, float y, float w, float h) => UIBox2.FromDimensions(x, y, w, h);
    private void Fill(UIBox2 box, Color color, float tilt = 0) => _tiles.Add(new Tile(box, color, Tilt: tilt));

    private void Print(UIBox2 box, string text, Color color, TextStyle? style = null, int align = 0,
        Color? hover = null, int lane = -1)
        => _tiles.Add(new Tile(box, color, Text: text, Style: style ?? _small, Align: align,
            HoverTint: hover, Lane: lane));

    private void Picture(UIBox2 box, Texture texture, Color? color = null, float tilt = 0)
        => _tiles.Add(new Tile(box, color ?? Color.White, texture, Tilt: tilt));

    private void Card(UIBox2 box, byte card, Color? outline = null, bool dim = false, float tilt = 0,
        Motion? motion = null, int lane = -1, int target = -1)
    {
        _tiles.Add(new Tile(box, dim ? Color.FromHex("#b7ad9e") : Color.White,
            Tilt: tilt, Card: card, Edge: outline, Motion: motion, Lane: lane, Target: target));
    }

    private void Rebuild()
    {
        HideTooltip();
        _playPreview = null;
        _tiles.Clear();
        _hits.Clear();
        if (!_ready)
        {
            Picture(Box(0, 0, 1000, 620), _backgrounds["felt"].Frame0);
            Fill(Box(0, 0, 1000, 620), Wash);
            Print(Box(200, 262, 600, 42), L(_retryAt == null ? "no-response" : "loading"), Paper, _heading);
            if (_retryAt == null)
                Button(Box(382, 330, 236, 42), L("retry"), RequestView, Amber);
        }
        else if (_help)
            Help();
        else if (EditingDeck)
            Lobby();
        else
            Game();
    }

    private float Zoom => Math.Min(PixelSize.X / 1000f, PixelSize.Y / 620f);
    private Vector2 Offset => (new Vector2(PixelSize.X, PixelSize.Y) - new Vector2(1000, 620) * Zoom) / 2;
    private Vector2 CursorPosition => (_pointer - Offset) / Zoom;
    private UIBox2 Screen(UIBox2 box) => UIBox2.FromDimensions(Offset + box.TopLeft * Zoom, box.Size * Zoom);

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);
        if (Zoom <= 0)
            return;

        handle.DrawRect(UIBox2.FromDimensions(Vector2.Zero, PixelSize), Ink);
        var basis = handle.GetTransform();
        var hover = Moving ? null : Pick();
        var preview = PreviewPlay(hover);
        UIBox2? focus = !_dragging && hover is { Area: false, Lane: < 0, Hand: < 0 } hit ? hit.Box : null;
        foreach (var item in _tiles)
        {
            var tile = item.HoverTint is { } tint && focus is { } area && area.Contains(item.Box.Center)
                ? item with { Tint = tint }
                : item;
            if (preview is { Caption: not null } play && tile.Lane >= 0)
                tile = PreviewGroup(tile, play);
            if (tile.Card != None)
            {
                DrawCard(handle, tile, hover);
                continue;
            }

            var box = Screen(tile.Box);
            if (tile.Tilt != 0)
                handle.SetTransform(Matrix3x2.CreateRotation(tile.Tilt, box.Center) * basis);
            if (tile.Image != null)
                handle.DrawTextureRect(tile.Image, box, tile.Tint);
            else if (tile.Text != null)
                DrawText(handle, box, tile);
            else
                handle.DrawRect(box, tile.Tint);
            if (tile.Tilt != 0)
                handle.SetTransform(basis);
        }

        if (_ready && !_help && EditingDeck)
            DrawDeckPreview(handle, hover?.Preview ?? GridPreviewAt(CursorPosition));

        if (_flight != null)
            DrawFlight(handle);
        else if (_dragging)
            DrawDrag(handle, hover, preview);
        else if (preview != null)
            PaintCard(handle, preview.Box, preview.Card, preview.Tilt, Color.White.WithAlpha(0.7f), Mint, 0.5f);
        else if (_resultBanner != null)
            DrawResultBanner(handle);
    }

    private void DrawText(DrawingHandleScreen handle, UIBox2 box, Tile tile)
    {
        // At the engine's default 96 dpi the 12 pt fonts have a 16 px em. Use whole pixel
        // sizes so a resize doesn't leave a separate glyph atlas for every fractional zoom.
        const float em = 16f;
        var font = tile.Style.Face;
        var pixels = Math.Max(1, MathF.Round(Zoom * tile.Style.Pixels));
        var width = Math.Max(1, box.Width - 2);
        var text = tile.Text!;
        var length = text.Length;
        var size = handle.GetDimensions(font, text, pixels / em);
        var minimum = Math.Max(1, MathF.Round(Zoom * 14));
        while (size.X > width && pixels > minimum)
        {
            pixels = Math.Max(minimum, MathF.Floor(pixels * width / size.X));
            size = handle.GetDimensions(font, text, pixels / em);
        }

        // A long character name should not turn into a line of tiny, unreadable letters.
        var scale = pixels / em;
        var shorten = size.X > width;
        if (shorten)
        {
            size.X = handle.GetDimensions(font, "…", scale).X;
            length = 0;
            foreach (var rune in text.EnumerateRunes())
            {
                var advance = font.GetCharMetrics(rune, scale)?.Advance ?? 0;
                if (size.X + advance > width)
                    break;
                size.X += advance;
                length += rune.Utf16SequenceLength;
            }
        }

        var origin = box.Center - size / 2;
        origin.X += tile.Align * (box.Width - size.X) / 2;
        origin = new Vector2(MathF.Round(origin.X), MathF.Round(origin.Y));
        var line = text.AsSpan(0, length);
        var advanceX = handle.DrawString(font, origin, line, scale, tile.Tint).X;
        if (shorten)
            handle.DrawString(font, origin + new Vector2(advanceX, 0), "…", scale, tile.Tint);
    }

    private Hit? Pick()
    {
        if (Zoom <= 0)
            return null;
        var point = CursorPosition;
        // A click on the result must not open the caravan underneath it.
        if (point.X < BoardWidth && ResultOpacity > 0)
            return null;
        for (var i = _hits.Count - 1; i >= 0; i--)
        {
            var hit = _hits[i];
            var local = hit.Tilt == 0 ? point : Vector2.Transform(point,
                Matrix3x2.CreateRotation(-hit.Tilt, hit.Box.Center));
            if (!hit.Box.Contains(local))
                continue;
            // Do not grab a different card while the hand is still being dealt or rearranged.
            if (hit.Hand >= 0 && HandMotion(South, hit.Hand) != null)
                return null;
            return hit;
        }
        return null;
    }

    protected override void EnteredTree()
    {
        base.EnteredTree();
        _input.FirstChanceOnKeyEvent += OnKey;
    }

    protected override void ExitedTree()
    {
        StopDrag();
        _shortcuts.Clear();
        _input.FirstChanceOnKeyEvent -= OnKey;
        base.ExitedTree();
    }

    private void OnKey(KeyEventArgs ev, KeyEventType type)
    {
        if (ev.Key is not (Keyboard.Key.Q or Keyboard.Key.E or Keyboard.Key.R))
            return;
        if (type == KeyEventType.Up)
        {
            _shortcuts.Remove(ev.Key);
            return;
        }
        // A held shortcut must not turn into a world action after the cursor leaves the table.
        if (type == KeyEventType.Repeat)
        {
            if (_shortcuts.Contains(ev.Key))
                ev.Handle();
            return;
        }
        if (ev.Handled || ev.Control || ev.Alt || ev.Shift || UserInterfaceManager.KeyboardFocused != null)
            return;

        var held = _held >= 0 && UserInterfaceManager.ControlFocused == this;
        if (!held && (UserInterfaceManager.CurrentlyHovered != this || _view.Phase == CaravanPhase.Lobby && !_help))
            return;

        _shortcuts.Add(ev.Key);
        ev.Handle();
        if (Moving)
            return;
        if (ev.Key == Keyboard.Key.R)
        {
            if (held)
                StopDrag();
            else
                Cancel();
        }
        else if (held || !MyTurn || _help || _resign)
            return;
        else if (ev.Key == Keyboard.Key.Q)
            Discard();
        else if (ev.Key == Keyboard.Key.E && !Opening)
            Disband();
        else
            return;
        Rebuild();
    }
}
