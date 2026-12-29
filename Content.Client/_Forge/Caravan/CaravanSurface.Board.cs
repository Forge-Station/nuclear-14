using System.Numerics;
using Content.Shared._Forge.Caravan;
using static Content.Shared._Forge.Caravan.CaravanRules;

namespace Content.Client._Forge.Caravan;

public sealed partial class CaravanSurface
{
    private string Player(int side) => _view.Bot == side ? L("bot") : _view.Names[side];
    private static string Route(int lane) => L("route-" + lane);
    private readonly List<(float Offset, int Factor)> _multipliers = new();
    private readonly RowInfo[] _rows = new RowInfo[6];
    private readonly List<int>[] _numbers = [new(), new(), new(), new(), new(), new()];
    private const float BoardWidth = 800;
    private const float Middle = BoardWidth / 2;
    private static float Column(int lane) => Middle + (lane % 3 - 1) * 255;

    // Other players' hand indices are private. Animate the outermost back instead.
    private static int PlayedSlot(CaravanView move, int count)
        => move.Seat == move.LastSeat && move.LastIndex != None ? move.LastIndex : count - 1;

    private static (UIBox2 Box, float Tilt) HandSlot(int i, int count, bool south)
    {
        var offset = i - (count - 1) / 2f;
        var width = count switch { 8 => 65, 7 => 72, _ => 78 };
        var spacing = count <= 5 ? 93 : 596 / count;
        var height = width * 1.4f;
        var x = Middle + (south ? offset : -offset) * spacing;
        var y = 491 + offset * offset;
        var tilt = offset * 0.052f;
        return (Box(x - width / 2f, south ? y : 620 - y - height, width, height), tilt);
    }

    private void Game()
    {
        Picture(Box(0, 0, BoardWidth, 620), _backgrounds["table"].Frame0);
        Picture(Box(BoardWidth, 0, 1000 - BoardWidth, 620), _panels["ledger"].Frame0);
        _flight?.Removed.Clear();
        DrawSeat(1 - South);
        for (var lane = 0; lane < _rows.Length; lane++)
            DrawLane(lane);
        DrawSeat(South);

        if (_landing is { } drop)
        {
            var (box, tilt) = _mode == CaravanAction.Discard
                ? DiscardSlot(South, _view.DiscardCounts[South] + 1)
                : Destination(_lane, _target, Selected);
            Card(box, Selected, tilt: tilt, motion: drop.Motion);
        }
        Sidebar();
        // A missed drop can start over a different card or the notebook.
        if (_view.Seat >= 0)
            DrawHand(South, returning: true);
        if (_detail >= 0)
            Detail();
    }

    private void DrawLane(int lane)
    {
        var south = lane / 3 == South;
        var center = Column(lane);
        var row = _view.Rows[lane];
        var info = _rows[lane];
        var y = south ? 310 : 276;
        if (!Opening || row.Length != 0)
            Print(Box(center - 101, y + 1, 49, 32), info.Total.ToString(),
                info.Total > 26 ? Oxide : Graphite, _total);
        Print(Box(center - 48, y + 1, 99, 32), Route(lane), Graphite, _handwriting, hover: Oxide, lane: lane);
        if (info.Suit >= 0)
        {
            var suitColor = info.Suit is 1 or 3 ? Oxide : Graphite;
            Print(Box(center + 71, y - 1, 25, 32), Suits[info.Suit], suitColor, _symbol);
            Direction(center + 60, y + 16, info.Direction, Graphite);
        }
        if (Leader(info.Total, _rows[(lane + 3) % 6].Total) == 0)
        {
            var (dx, dy, tilt) = (lane % 3) switch
            {
                0 => (-108, 6, -0.22f),
                1 => (112, 11, 0.30f),
                _ => (114, -4, -0.08f),
            };
            Picture(Box(center + dx - 16, y - 6 + (south ? dy : -dy), 32, 45), _cap, tilt: tilt);
        }

        if (row.Length > 0)
            _hits.Add(new Hit(Box(center - 103, y, 206, 33), () => ShowDetail(lane)));

        if (MyTurn)
            _hits.Add(new Hit(Box(center - 121, south ? 347 : 149, 242, 124), Lane: lane, Area: true));

        var incoming = -1;
        if (_flight?.Result is { LastAction: CaravanAction.Play } move && move.LastLane == lane)
            incoming = Number(move.LastCard) ? row.Length : move.LastTarget;
        else if (_landing != null && _lane == lane)
            incoming = Number(Selected) ? row.Length : _target;

        if (row.Length == 0 && incoming < 0)
        {
            var empty = PileBox(lane, 0);
            Recess(empty);
            if (south && MyTurn)
                Print(empty, "+", Muted, _total);
        }

        _multipliers.Clear();
        var edge = 0f;
        for (var group = 0; group < _numbers[lane].Count; group++)
        {
            var box = PileBox(lane, group, incoming);
            if (group == 0)
                edge = 2 * center - (south ? box.Left : box.Right);
            var factor = Group(lane, group, box, south, false);
            if (factor > 1)
                _multipliers.Add((south ? box.Top - 349 : 271 - box.Bottom, factor));
        }
        DrawMultipliers(edge, south);
    }

    private void Direction(float x, float y, int step, Color color)
    {
        if (step == 0)
            return;
        var tip = y - 8 * step;
        Stroke(x, tip, x, y + 9 * step, 2, color);
        Stroke(x - 6, tip + 6 * step, x + 0.5f, tip - 0.5f * step, 2, color);
        Stroke(x + 6, tip + 6 * step, x - 0.5f, tip - 0.5f * step, 2, color);
    }

    private void DrawHand(int side, bool returning = false)
    {
        var own = side == _view.Seat;
        var count = _view.HandCounts[side];
        for (var i = 0; i < count; i++)
        {
            if (_flight?.Result is { LastAction: CaravanAction.Play or CaravanAction.Discard } move &&
                move.LastSeat == side && i == PlayedSlot(move, count))
                continue;

            var motion = HandMotion(side, i);
            if ((motion is { FromTilt: not null }) != returning)
                continue;

            var (box, tilt) = HandSlot(i, count, side == South);
            if (!own)
            {
                Card(box, Back, tilt: side == South ? tilt : tilt + MathF.PI, motion: motion);
                continue;
            }

            var card = _view.Hand[i];
            var selected = _selected == i;
            if (_landing != null && selected)
                continue;
            if (selected)
                box = box.Translated(new Vector2(0, -2));
            if (!_dragging || _held != i)
            {
                var dim = Opening && !Number(card) && !selected && _mode != CaravanAction.Discard;
                Card(box, card, selected ? Selection : null, dim, tilt, motion);
            }
            if (!_resign && MyTurn)
                _hits.Add(new Hit(box, Hand: i, Tilt: tilt));
        }
    }

    private static float Tilt(int lane, int i) => ((lane * 7 + i * 5 + 2) % 11 - 5) * 0.014f;

    private (UIBox2 Box, float Tilt) Destination(int lane, int target, byte card)
    {
        var row = _view.Rows[lane];
        if (Number(card))
            return (PileBox(lane, _numbers[lane].Count, row.Length), Tilt(lane, row.Length));

        var box = PileBox(lane, _numbers[lane].IndexOf(target), target);
        var index = Next(row, target);
        return (FaceBox(box, index - target, lane / 3 == South), Tilt(lane, index));
    }

    // Reserve room for a pending number at the end or a face card beside its target.
    private UIBox2 PileBox(int lane, int index, int incoming = -1)
    {
        var row = _view.Rows[lane];
        var numbers = _numbers[lane];
        var target = index < numbers.Count ? numbers[index] : row.Length;
        var count = numbers.Count + (incoming == row.Length ? 1 : 0);
        var localFaces = target == row.Length ? 0 : Next(row, target) - target - 1 + (incoming == target ? 1 : 0);
        var width = count switch { <= 1 => 80, 2 => 72, 3 => 66, 4 => 60, 5 => 56, _ => 54 };
        var height = width * 1.4f;
        var gap = Math.Max(1, count - 1);
        var dy = count < 2 ? 4 : (120 - height) * index / gap;
        // A face occupies space before the next number, including while it is landing.
        var faces = row.Length + (incoming >= 0 ? 1 : 0) - count;
        var preceding = target - index + (incoming >= 0 && incoming < target ? 1 : 0);
        var spread = Spread(width);
        var step = width * 0.44f;
        var length = Math.Max(0, count - 1) * step + faces * spread;
        var available = Math.Min(222 - width, length);
        var offset = (index * step + preceding * spread) * available / Math.Max(1, length);
        var dx = Math.Min(offset, available - localFaces * spread) - available / 2;
        var south = lane / 3 == South;
        return Box(Column(lane) + (south ? dx : -dx) - width / 2f,
            south ? 349 + dy : 271 - height - dy, width, height);
    }

    private static float Spread(float width) => Math.Min(width * 0.57f, (213 - width) / 3);

    private static UIBox2 FaceBox(UIBox2 box, int offset, bool south)
        => box.Translated(new Vector2(Spread(box.Width) * (south ? offset : -offset), 0));

    private int Group(int lane, int group, UIBox2 box, bool south, bool detail)
    {
        var row = _view.Rows[lane];
        var index = _numbers[lane][group];
        var end = Next(row, index);
        var selected = !Moving && !_dragging && _lane == lane && (index == _target || _mode == CaravanAction.Disband);
        var removed = !detail && LeavesTable(lane, index);
        var multiplier = 1;
        var motion = detail ? null : LayoutMotion(lane, group);
        for (var i = index; i < end; i++)
        {
            var face = FaceBox(box, i - index, south);
            var tilt = detail ? 0 : Tilt(lane, i);
            var slide = motion;
            if (i > index && motion is { } anchor)
                slide = anchor with { From = anchor.From + (face.Center - box.Center) };
            var card = CardId(row[i]);
            if (removed)
                _flight!.Removed.Add(new Removal(face, card, tilt, slide?.From ?? face.Center,
                    CardOwner(lane, row[i])));
            else
                Card(face, card, selected ? Selection : null, tilt: tilt, motion: slide, lane: lane, target: index);
            if (MyTurn)
                _hits.Add(new Hit(face, Lane: lane, Target: index, Tilt: tilt));
            if (Rank(card) == 13)
                multiplier *= 2;
        }
        return removed ? 1 : multiplier;
    }

    // Keep marks outside the fan. Adjacent cards can be closer than one line of text.
    private void DrawMultipliers(float edge, bool south)
    {
        if (_multipliers.Count == 0)
            return;
        var step = Math.Min(22f, 120f / _multipliers.Count);
        var next = 0f;
        for (var i = 0; i < _multipliers.Count; i++)
        {
            var (offset, factor) = _multipliers[i];
            var limit = 120 - step * (_multipliers.Count - i);
            var position = Math.Min(limit, Math.Max(offset, next));
            Multiplier(south ? edge + 1 : edge - 30, south ? 349 + position : 249 - position, factor);
            next = position + step;
        }
    }

    private void Multiplier(float x, float y, int factor)
    {
        var mark = "×" + factor;
        Print(Box(x + 1, y + 1, 29, 22), mark, Shadow, _label);
        Print(Box(x, y, 29, 22), mark, Chalk, _label);
    }

    // Large stacks stay individually targetable, even when only a sliver of each card is visible.
    private void Detail()
    {
        var lane = _detail;
        var row = _view.Rows[lane];
        _hits.Clear();
        Fill(Box(0, 0, 1000, 620), Shadow);
        Picture(Box(90, 43, 820, 534), _backgrounds["felt"].Frame0);
        Print(Box(180, 59, 640, 45), Route(lane) + "   " + _rows[lane].Total, Paper, _total);
        var numbers = _numbers[lane];
        var visible = Math.Min(6, numbers.Count - _page * 6);
        for (var slot = 0; slot < visible; slot++)
        {
            var group = _page * 6 + slot;
            var i = numbers[group];
            var line = slot / 3;
            var columns = Math.Min(3, visible - line * 3);
            var center = 500 + 260 * (slot % 3) - 130 * (columns - 1);
            var y = visible <= 3 ? 216 : 124 + 185 * line;
            var faces = Next(row, i) - i - 1;
            var width = 80 + faces * Spread(80);
            var factor = Group(lane, group, Box(center - width / 2, y, 80, 112), true, true);
            if (factor > 1)
                Multiplier(center + width / 2 + 1, y, factor);
            var labels = new List<string>();
            for (var j = i; j <= i + faces; j++)
                labels.Add(Code(CardId(row[j])));
            Print(Box(center - 115, y + 120, 230, 28), string.Join("  ", labels), Paper);
        }
        if (_page > 0)
            Button(Box(163, 502, 110, 39), "←", () => _page--);
        Button(Box(380, 502, 240, 39), L("return"), () => _detail = -1, Amber);
        if ((_page + 1) * 6 < numbers.Count)
            Button(Box(727, 502, 110, 39), "→", () => _page++);
    }
}
