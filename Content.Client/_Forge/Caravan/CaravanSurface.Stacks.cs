using Content.Shared._Forge.Caravan;
using Robust.Client.UserInterface.CustomControls;
using static Content.Shared._Forge.Caravan.CaravanRules;

namespace Content.Client._Forge.Caravan;

public sealed partial class CaravanSurface
{
    private Motion? _discardMotion;

    // Keep the draw pile at each player's right hand, including when the seats are reversed.
    private UIBox2 StackBox(int side, bool discard, int count)
    {
        var south = side == South;
        const int width = 64;
        var left = south == discard;
        // Leave the leather count visible even beneath a full, tilted discard pile.
        var depth = count > 1 ? 2f + (count - 2) * 0.16f : 0;
        var x = (left ? 62 : BoardWidth - 62) + depth * 0.45f;
        var y = (south ? 558 : 71) - depth;
        return Box(x - width / 2f, y - width * 0.7f, width, width * 1.4f);
    }

    private static float StackTilt(bool discard, int count)
        => discard ? ((count * 7) % 13 - 6) * 0.021f : 0.022f;

    private (UIBox2 Box, float Tilt) DiscardSlot(int side, int count)
        => (StackBox(side, true, count), StackTilt(true, count));

    private Tooltip? StackTooltip()
    {
        if (!_ready || _help || _detail >= 0 || _dragging || _held >= 0 || _flight != null ||
            _view.Phase == CaravanPhase.Lobby || Zoom <= 0)
            return null;

        var point = CursorPosition;
        if (!Box(12, 5, BoardWidth - 24, 143).Contains(point) &&
            !Box(12, 472, BoardWidth - 24, 143).Contains(point))
            return null;

        var side = point.Y < 310 ? 1 - South : South;
        if (point.X is > 102 and < BoardWidth - 102)
            return new Tooltip { Text = Player(side) };

        var discard = (side == South) == (point.X < Middle);
        var count = discard ? _view.DiscardCounts[side] : _view.Remaining[side];
        var text = $"{Player(side)}\n{L(discard ? "pile" : "stock")}  {count}";
        if (Pick() is { DiscardPile: true })
            text += "\n" + L(Opening ? "drag-exchange" : "drag-discard");
        return new Tooltip { Text = text };
    }

    private void DrawSeat(int side)
    {
        Stack(side, false, _view.Remaining[side], Back);
        var top = _view.DiscardTops[side];
        Stack(side, true, _view.DiscardCounts[side], top == None ? Back : top);
        DrawHand(side);
    }

    private void Stack(int side, bool discard, int count, byte top)
    {
        var box = StackBox(side, discard, 1);
        var labelY = side == South ? 481 : 121;
        var center = box.Center.X;
        if (count >= 10)
            Picture(Box(center - 13, labelY, 14, 18), _stackDigits[count / 10], Chalk);
        Picture(Box(center - (count >= 10 ? 1 : 7), labelY, 14, 18),
            _stackDigits[count % 10], count == 0 ? Muted : Chalk);

        if (count == 0)
            Recess(box);

        var face = StackBox(side, discard, count);
        Color? edge = null;
        if (discard && side == South && MyTurn && !_resign)
        {
            var area = face + (-6, -6, 6, 6);
            _hits.Add(new Hit(area, Discard, DiscardPile: true));
            if (_dragging || _mode == CaravanAction.Discard)
                edge = DiscardEdge;
            if (count == 0)
            {
                if (edge is { } tint)
                    Picture(area, _outline, tint.WithAlpha(0.15f));
                CarvedLabel(box, Opening ? "swap-label" : "discard-label", edge == null ? Muted : Paper, _pencil);
            }
        }
        if (count == 0)
            return;

        // Draw a bounded number of paper edges, irrespective of how many cards are in the deck.
        var turn = side == South ? 0 : MathF.PI;
        if (count > 1)
        {
            Card(box, Back, tilt: turn + StackTilt(discard, count - 1));
            for (var y = box.Bottom; y > face.Bottom; y -= 2)
            {
                var x = box.Left + (box.Bottom - y) * 0.45f;
                Fill(Box(x + 1, y - 2, box.Width - 3, 2), Copper);
                Fill(Box(x + 1, y - 1, box.Width - 3, 1), Paper);
                Fill(Box(x, y - box.Height + 2, 1, box.Height - 4), Muted);
            }
            if (discard && count > 2)
                Card(StackBox(side, true, count / 2), Back, tilt: turn + StackTilt(true, count - 2));
        }
        Card(face, top, edge, tilt: StackTilt(discard, count) + (top == Back ? turn : 0),
            motion: discard && side == South ? _discardMotion : null);
    }
}
