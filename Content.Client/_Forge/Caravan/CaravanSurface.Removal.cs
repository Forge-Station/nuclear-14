using System.Numerics;
using Content.Shared._Forge.Caravan;
using Robust.Client.Graphics;
using static Content.Shared._Forge.Caravan.CaravanRules;

namespace Content.Client._Forge.Caravan;

public sealed partial class CaravanSurface
{
    private const float MarkTime = 0.57f;
    private const float SweepTime = 0.92f;
    private readonly record struct Removal(UIBox2 Box, byte Card, float Tilt, Vector2 From, int Owner);

    // Preview and sweep use the original indices. Both decks may contain the same number.
    private bool RemovesGroup(byte card, int lane, int target, int groupLane, int index)
        => lane == groupLane && target == index
            ? Rank(card) == 11
            : card == Joker && Removes(card, _view.Rows[lane][target], _view.Rows[groupLane][index]);

    private bool LeavesTable(int lane, int index) => _flight?.Result switch
    {
        { LastAction: CaravanAction.Disband } move => move.LastLane == lane,
        { LastAction: CaravanAction.Play } move =>
            RemovesGroup(move.LastCard, move.LastLane, move.LastTarget, lane, index),
        _ => false,
    };

    private void DrawRemovals(DrawingHandleScreen handle, Flight flight, float elapsed, float approach)
    {
        var cards = flight.Removed;
        var count = cards.Count + (flight.Jack ? 1 : 0);
        for (var i = 0; i < count; i++)
        {
            if (i == cards.Count && elapsed < 0)
                break;
            var card = i < cards.Count
                ? cards[i]
                : new Removal(flight.To, flight.Card, flight.Tilt, flight.To.Center, flight.Result.LastSeat);
            var (dest, destTilt) = DiscardSlot(card.Owner, flight.Result.DiscardCounts[card.Owner]);

            // A whole caravan takes the same time to clear as a small pile.
            var order = i / (float) Math.Max(1, count - 1);
            var delay = 0.20f * order;
            var t = Math.Clamp((elapsed - MarkTime - delay) / (SweepTime - 0.25f), 0, 1);
            var u = Ease(t);
            var raise = Math.Clamp(elapsed / 0.18f, 0, 1);
            var lift = MathF.Sin(t * MathF.PI);
            var from = Vector2.Lerp(card.From, card.Box.Center, approach);
            from.Y -= raise * 6;
            var center = Vector2.Lerp(from, dest.Center, u);
            center.Y += (card.Owner == South ? -1 : 1) * lift * (28 + 26 * order);
            var w = MathHelper.Lerp(card.Box.Width, dest.Width, u) + 6 * lift;
            var box = CardBox(center, w, 1.4f * w);
            var tilt = card.Tilt * (1 - u) + lift * (0.25f - order * 0.47f) + u * destTilt;
            PaintCard(handle, box, card.Card, tilt, Color.White, elapsed < 0 ? Amber : Red, raise + lift);
        }
    }

    private void DiscardPanel(Flight flight)
    {
        var view = flight.Result;
        var action = view.LastAction switch
        {
            CaravanAction.Discard => L("discarded"),
            CaravanAction.Disband => L("disbanded"),
            _ => Code(flight.Card) + "   " + Route(view.LastLane),
        };
        Entry(59, view.LastSeat == _view.Seat ? L("you") : Player(view.LastSeat), _handwriting);
        Entry(113, action, _handwriting);
        Entry(143, L("pile"), _handwriting, Oxide);
        var y = 274;
        for (var i = 0; i < view.Rows.Length; i++)
        {
            var before = _rows[i].Total;
            var after = Inspect(view.Rows[i]).Total;
            if (before == after)
                continue;
            Print(Box(818, y, 91, 20), Route(i), Chalk, _small, -1);
            Print(Box(910, y, 72, 20), $"{before} → {after}", Amber, _small, 1);
            y += 20;
        }
        var both = view.DiscardCounts[0] > _view.DiscardCounts[0] && view.DiscardCounts[1] > _view.DiscardCounts[1];
        y = both ? 406 : 426;
        for (var side = 0; side < 2; side++)
        {
            var added = view.DiscardCounts[side] - _view.DiscardCounts[side];
            if (added <= 0)
                continue;
            var top = view.DiscardTops[side];
            Card(Box(824, y, 42, 59), top == None ? Back : top, tilt: -0.07f);
            Print(Box(876, y, 107, 28), side == _view.Seat ? L("you") : Player(side), Chalk, _small, -1);
            Print(Box(876, y + 27, 107, 31), $"+{added}", Amber, _handwriting, -1);
            y += 86;
        }
    }
}
