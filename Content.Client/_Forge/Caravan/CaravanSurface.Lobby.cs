using System.Numerics;
using Content.Shared._Forge.Caravan;
using Robust.Client.Graphics;
using static Content.Shared._Forge.Caravan.CaravanRules;

namespace Content.Client._Forge.Caravan;

public sealed partial class CaravanSurface
{
    private static readonly Color Carmine = Color.FromHex("#8e342b");
    private static readonly Color CardStock = Color.FromHex("#eee9df");
    private static readonly Color FadedRed = Color.FromHex("#d89a84");

    private static readonly Vector2 GridOrigin = new(50, 129);
    private static readonly Vector2 GridStep = new(52, 88);
    private static readonly Vector2 GridCard = new(46, 65);
    private (byte Card, string Text)? _preview;

    // Bridge the gutters for the preview only. Clicks still require a hit on the card itself.
    internal static byte GridPreviewAt(Vector2 point)
    {
        point -= GridOrigin;
        var last = new Vector2(Ranks.Length - 1, Suits.Length - 1);
        if (!UIBox2.FromDimensions(Vector2.Zero, last * GridStep + GridCard).Contains(point))
            return None;

        var cell = (point + (GridStep - GridCard) / 2) / GridStep;
        return (byte) ((int) cell.Y * Ranks.Length + (int) cell.X);
    }

    private void Toggle(ulong mask)
        => SetDraft((_draft & mask) == mask ? _draft & ~mask : _draft | mask);

    private void SetDraft(ulong deck)
    {
        var changed = BitOperations.PopCount(_draft ^ deck);
        if (_view.Seat >= 0 || changed == 0)
            return;

        if (changed == 1)
            PlayCardSound(deck > _draft ? PlaceSound : TakeSound, -6f);
        else
            PlayCardSound(SweepSound, -7f);
        _draft = deck;
    }

    private void Lobby()
    {
        Picture(Box(0, 0, 752, 620), _backgrounds["case"].Frame0);
        Picture(Box(752, 0, 248, 620), _panels["register"].Frame0);
        var waiting = _view.Seat >= 0;
        var valid = ValidDeck(_draft);
        var count = BitOperations.PopCount(_draft);
        Print(Box(38, waiting ? 6 : 18, 455, 30), L(waiting ? "waiting" : "editor"), Paper, _total, -1);
        if (waiting)
            Print(Box(38, 34, 480, 26), L("edit-locked"), Chalk, _handwriting, -1);

        for (var i = 0; i < Ranks.Length; i++)
        {
            var box = Box(GridOrigin.X + i * GridStep.X, 91, GridCard.X, 26);
            Mark(box.Center, Ranks[i], Chalk, Amber);
            if (!waiting)
                _hits.Add(new Hit(box, ToggleMask: RankMask(i + 1)));
        }
        for (var i = 0; i < Suits.Length; i++)
        {
            var box = Box(15, GridOrigin.Y + i * GridStep.Y, 34, GridCard.Y);
            Mark(box.Center, SuitNames[i], i % 2 == 0 ? Chalk : FadedRed, Amber);
            if (!waiting)
                _hits.Add(new Hit(box, ToggleMask: 8191UL << (13 * i)));
        }

        for (byte i = 0; i <= Joker; i++)
        {
            var box = i == Joker
                ? Box(39, 502, 60, 84)
                : UIBox2.FromDimensions(GridOrigin + new Vector2(i % Ranks.Length, Suit(i)) * GridStep, GridCard);
            DraftCard(box, i, Contains(_draft, i));
            // Keep the card preview available while the seated player's deck is locked.
            _hits.Add(new Hit(box, Preview: i, ToggleMask: 1UL << i));
        }

        Print(Box(105, 525, 87, 36), L("joker"), Chalk, _handwriting);
        var saved = _draft == _view.Deck;
        var status = valid
            ? L(saved ? "saved" : "unsaved")
            : Loc.GetString("caravan-missing", ("count", Minimum - count));
        Print(Box(320, 511, 380, 32), status, valid && saved ? Graphite : Oxide, _handwriting);

        Print(Box(790, 46, 92, 33), L("deck"), Graphite, _handwriting, -1);
        Print(Box(879, 46, 83, 33), $"{count} / {Joker + 1}", valid ? Graphite : Oxide, _total, 1);
        Print(Box(779, 79, 194, 27), L("minimum"), valid ? Graphite : Oxide, _pencil);

        if (waiting)
        {
            SeatName(Player(_view.Seat), onPaper: true);
            Print(Box(782, 222, 188, 37), L("free-seat"), Graphite, _pencil);
            DeckAction(476, "release", () => Send(CaravanAction.Leave));
        }
        else
        {
            Preset(134, L("standard"), _prototypes.Index(CaravanDeckPrototype.Standard).Mask);
            Preset(178, L("trader"), _prototypes.Index(CaravanDeckPrototype.Trader).Mask);
            Preset(222, L("saboteur"), _prototypes.Index(CaravanDeckPrototype.Saboteur).Mask);

            PaperAction(Box(780, 274, 94, 37), "all", () => SetDraft(FullDeck));
            PaperAction(Box(878, 274, 94, 37), "none", () => SetDraft(0));
            PaperAction(Box(779, 327, 194, 37), "save",
                valid && !saved ? () => Send(CaravanAction.Save) : null);

            var occupied = _view.Names[0].Length != 0;
            if (occupied)
                SeatName(Player(0), onPaper: false);

            DeckAction(441, occupied ? "join" : "ready", valid ? () => Send(CaravanAction.Ready) : null);
            if (_view.BotAllowed)
                DeckAction(484, "bot-game", valid ? () => Send(CaravanAction.Bot) : null);
        }

        DeckAction(562, "rules", () => _help = true);
    }

    private void SeatName(string name, bool onPaper)
    {
        var top = onPaper ? Box(782, 134, 188, 37) : Box(775, 391, 202, 22);
        var bottom = onPaper ? Box(782, 178, 188, 37) : Box(775, 413, 202, 26);
        var ink = onPaper ? Graphite : Paper;

        // Use both lines for long names, breaking at the space nearest the middle.
        var split = -1;
        if (name.Length > 18)
        {
            for (var i = 1; i < name.Length - 1; i++)
            {
                if (name[i] == ' ' && Math.Abs(i - name.Length / 2) < Math.Abs(split - name.Length / 2))
                    split = i;
            }
        }

        if (split > 0)
        {
            Print(top, name[..split], ink, _handwriting);
            Print(bottom, name[(split + 1)..], ink, _handwriting);
            return;
        }

        Print(top, L("opponent"), onPaper ? Oxide : Muted, _pencil);
        Print(bottom, name, ink, _total);
    }

    private void Mark(Vector2 center, string state, Color ink, Color? hover = null)
    {
        var texture = _marks[state].Frame0;
        var box = UIBox2.FromDimensions(center - texture.Size / 2f, texture.Size);
        _tiles.Add(new Tile(box, ink, texture, HoverTint: hover));
    }

    private void DraftCard(UIBox2 box, byte card, bool active)
    {
        if (!active)
        {
            if (card == Joker)
            {
                Mark(box.Center, "star", Muted, Paper);
                return;
            }

            var color = Suit(card) is 1 or 3 ? FadedRed : Muted;
            var offset = new Vector2(Rank(card) == 10 ? 9 : 8, 0);
            Mark(box.Center - offset, Ranks[card % 13], color, Paper);
            Mark(box.Center + offset, SuitNames[Suit(card)], color, Paper);
            return;
        }

        if (card == Joker || Rank(card) is 1 or >= 11)
        {
            _tiles.Add(new Tile(box, CardStock, Tilt: card == Joker ? -0.04f : 0, Card: card, HoverTint: Color.White));
            return;
        }

        var suit = Suit(card);
        var ink = suit is 1 or 3 ? Carmine : Ink;
        _tiles.Add(new Tile(box, CardStock, _paper, HoverTint: Color.White));
        Mark(new Vector2(box.Center.X, box.Top + 18), Ranks[card % 13], ink);
        Mark(new Vector2(box.Center.X, box.Top + 46), SuitNames[suit], ink);
    }

    private void DrawDeckPreview(DrawingHandleScreen handle, byte card)
    {
        if (_preview == null || _preview.Value.Card != card)
        {
            var text = card == None ? L("preview") : Effect(card).Replace('\n', ' ');
            _preview = (card, text);
        }
        PaintCard(handle, Box(215, 489, 80, 112), card == None ? Back : card, -0.045f, Color.White, null, 0);
        var box = Box(320, 544, 380, 30);
        DrawText(handle, Screen(box), new Tile(box, Graphite, Text: _preview.Value.Text, Style: _pencil));
    }

    private void Preset(int y, string name, ulong deck)
    {
        var active = deck == _draft;
        if (active)
        {
            Stroke(790, y + 18, 796, y + 25, 2, Oxide);
            Stroke(795, y + 25, 807, y + 9, 2, Oxide);
        }
        var color = active ? Oxide : Graphite;
        var hover = active ? Ink : Oxide;
        Print(Box(815, y, 116, 37), name, color, _handwriting, -1, hover);
        Print(Box(935, y, 30, 37), BitOperations.PopCount(deck).ToString(), color, _handwriting, hover: hover);
        _hits.Add(new Hit(Box(782, y, 188, 37), () => SetDraft(deck)));
    }

    private void PaperAction(UIBox2 box, string key, Action? click)
        => Button(box, L(key), click, click == null ? Color.FromHex("#796347") : Oxide, Ink);

    private void DeckAction(int y, string key, Action? click)
        => CarvedButton(Box(776, y, 200, 39), key, click);
}
