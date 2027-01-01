using System.Numerics;
using Content.Shared._Forge.Caravan;
using Robust.Client.Graphics;
using static Content.Shared._Forge.Caravan.CaravanRules;

namespace Content.Client._Forge.Caravan;

public sealed partial class CaravanSurface
{
    private readonly record struct Motion(Vector2 From, TimeSpan Start, float Duration, bool Flip,
        bool WaitInDeck = false, float FromWidth = 0, float? FromTilt = null);
    private readonly Motion?[][] _handMotions = [new Motion?[OpeningHand], new Motion?[OpeningHand]];

    private static float Ease(float t) => t * t * (3 - 2 * t);

    private static UIBox2 CardBox(Vector2 center, float width, float height)
        => Box(center.X - width / 2, center.Y - height / 2, width, height);

    private static (byte Card, float Width) Flip(byte card, float width, float t, float minimum)
        => (t < 0.5f ? Back : card, width * Math.Max(minimum, Math.Abs(1 - 2 * t)));

    private void AnimateHands(CaravanView before)
    {
        var now = _time.CurTime;
        var deal = Opening && before.Phase == CaravanPhase.Lobby;
        if (deal && _ready)
            PlayCardSound(DealSound);

        for (var side = 0; side < _handMotions.Length; side++)
        {
            var motions = _handMotions[side];
            Array.Clear(motions);
            if (!deal && (side != _view.LastSeat || before.Seat != _view.Seat))
                continue;

            var own = side == _view.Seat;
            var count = _view.HandCounts[side];
            var previous = before.HandCounts[side];
            var drew = count == previous && _view.Remaining[side] < before.Remaining[side];
            if (drew && own)
                PlayCardSound(DrawSound);

            for (var i = 0; i < count; i++)
            {
                if (deal || drew && i == PlayedSlot(_view, count))
                {
                    var source = StackBox(side, false, _view.Remaining[side] + (deal ? count - i : 1));
                    var start = deal ? now + TimeSpan.FromSeconds(i * 0.045f) : now;
                    motions[i] = new Motion(source.Center, start, deal ? 0.30f : 0.32f, own, deal, source.Width);
                }
                else if (count + 1 == previous)
                {
                    var old = own ? Array.IndexOf(before.Hand, _view.Hand[i]) : i;
                    if (old < 0)
                        continue;
                    var (source, _) = HandSlot(old, previous, side == South);
                    motions[i] = new Motion(source.Center, now, 0.31f, false, FromWidth: source.Width);
                }
            }
        }
    }

    private Motion? HandMotion(int side, int index)
        => _handMotions[side][index] is { } motion && (_time.CurTime - motion.Start).TotalSeconds < motion.Duration
            ? motion : null;

    private Motion? LayoutMotion(int lane, int i)
    {
        if (_flight is { Result.LastAction: CaravanAction.Play, Travel: > 0 } flight &&
            flight.Result.LastLane == lane)
            return new Motion(PileBox(lane, i).Center, flight.Started, flight.Travel, false);
        if (_landing is { Motion: var drop } && _lane == lane)
        {
            var previous = PileBox(lane, i);
            return new Motion(previous.Center, drop.Start, drop.Duration, false, FromWidth: previous.Width);
        }
        return null;
    }

    private void DrawCard(DrawingHandleScreen handle, Tile tile, Hit? hover)
    {
        var box = tile.Box;
        var tilt = tile.Tilt;
        var tint = tile.Tint;
        var card = tile.Card;
        var lift = 0f;
        if (tile.Motion is { } motion)
        {
            var t = (float) (_time.CurTime - motion.Start).TotalSeconds / motion.Duration;
            if (t < 1)
            {
                if (t < 0 && motion.WaitInDeck)
                    return;
                t = Math.Max(0, t);
                var u = Ease(t);
                var center = Vector2.Lerp(motion.From, box.Center, u);
                var width = motion.FromWidth > 0 ? MathHelper.Lerp(motion.FromWidth, box.Width, u) : box.Width;
                var w = width;
                if (motion.FromTilt is { } fromTilt)
                {
                    lift = 1 - u;
                    tilt = MathHelper.Lerp(fromTilt, tilt, u);
                    tint = Color.InterpolateBetween(Color.White, tint, u);
                }
                else
                {
                    var travel = Math.Min(1, Vector2.Distance(motion.From, box.Center) / 90);
                    lift = MathF.Sin(t * MathF.PI) * travel;
                    center.Y += lift * (motion.From.Y < 88 ? 16 : -21);
                    w *= 1 + 0.08f * lift;
                    tilt += lift * 0.11f;
                }
                var h = box.Height * width / box.Width;
                if (motion.Flip)
                    (card, w) = Flip(card, w, t, 0.03f);
                box = CardBox(center, w, h);
            }
        }

        if (!_dragging && hover is { Hand: >= 0 } hit && hit.Box == tile.Box)
        {
            tint = Color.White;
            if (tile.Edge == null)
                box = box.Translated(new Vector2(0, -4));
            tilt *= 0.5f;
        }
        PaintCard(handle, box, card, tilt, tint, tile.Edge, lift);
    }

    private void PaintCard(DrawingHandleScreen handle, UIBox2 box, byte card, float tilt,
        Color tint, Color? edge, float lift)
    {
        var rect = Screen(box);
        var basis = handle.GetTransform();
        handle.SetTransform(Matrix3x2.CreateRotation(tilt, rect.Center) * basis);
        var padded = CardFrame(rect);
        var shadow = Vector2.One * 4 * lift * Zoom;
        handle.DrawTextureRect(_shade, padded.Translated(shadow));
        if (edge != null)
            handle.DrawTextureRect(_outline, padded, edge.Value);
        handle.DrawTextureRect(_cards[card], rect, tint);
        handle.SetTransform(basis);
    }

    private void DrawFlight(DrawingHandleScreen handle)
    {
        var move = _flight!;
        var elapsed = (float) (_time.CurTime - move.Started).TotalSeconds;
        var discard = move.Result.LastAction == CaravanAction.Discard;
        var t = move.Travel == 0 ? 1f : Math.Clamp(elapsed / move.Travel, 0, 1);
        var progress = Ease(discard ? Math.Clamp((t - 0.12f) / 0.8f, 0, 1) : t);

        if (move.Removed.Count > 0)
            DrawRemovals(handle, move, elapsed - move.Travel, progress);
        if (move.Result.LastAction == CaravanAction.Disband || move.Jack && t >= 1)
            return;

        var center = Vector2.Lerp(move.From.Center, move.To.Center, progress);
        var lift = MathF.Sin(progress * MathF.PI);
        var fromBack = move.Result.LastSeat != _view.Seat;
        var width = MathHelper.Lerp(move.From.Width, move.To.Width, progress) + lift * 12;
        var height = width * 1.4f;
        var card = move.Card;
        if (fromBack && !discard)
            (card, width) = Flip(card, width, Math.Min(1, t * 1.5f), 0.04f);
        center.Y += (move.Result.LastSeat != South ? 22 : -26) * lift;
        var box = CardBox(center, width, height);
        var tilt = MathHelper.Lerp(move.StartTilt, move.Tilt, progress) - 0.16f * lift;
        if (card == Back && move.Result.LastSeat != South)
            tilt += MathF.PI;
        PaintCard(handle, box, card, tilt, Color.White, discard ? Red : null, lift);
    }
}
