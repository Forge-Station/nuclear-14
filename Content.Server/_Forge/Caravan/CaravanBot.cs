using Content.Shared._Forge.Caravan;
using static Content.Shared._Forge.Caravan.CaravanRules;

namespace Content.Server._Forge.Caravan;

public static class CaravanBot
{
    public static CaravanRequest OpenLane(byte[][] rows, IReadOnlyList<byte> hand)
    {
        byte lane = 3;
        while (lane < rows.Length && rows[lane].Length > 0)
            lane++;

        var rank = 0;
        byte best = 0;
        for (byte i = 0; i < hand.Count; i++)
        {
            if (!Number(hand[i]) || Rank(hand[i]) <= rank)
                continue;
            best = i;
            rank = Rank(hand[i]);
        }
        return new CaravanRequest(CaravanAction.Play, hand: best, lane: lane);
    }

    // One ply, bounded even if players keep building an unusually long overloaded caravan.
    public static CaravanRequest Choose(byte[][] rows, IReadOnlyList<byte> hand)
    {
        var trial = new byte[rows.Length][];
        Span<RowInfo> initial = stackalloc RowInfo[rows.Length];
        for (var i = 0; i < rows.Length; i++)
            initial[i] = Inspect(rows[i]);

        (CaravanAction Action, byte Hand, byte Lane, byte Target) best = (CaravanAction.Discard, 0, 0, 0);
        CaravanRequest Result() => new(best.Action, hand: best.Hand, lane: best.Lane, target: best.Target);
        var high = Score(rows, rows, initial) - 5;

        void Consider(CaravanAction action, byte index, byte lane, byte target, ReadOnlySpan<RowInfo> original)
        {
            var card = action == CaravanAction.Play ? hand[index] : None;
            rows.CopyTo(trial, 0);
            ApplyToBoard(trial, action, card, lane, target, 1);
            var score = Score(trial, rows, original) - (Number(card) ? 0 : 3);
            if (score > high)
            {
                high = score;
                best = (action, index, lane, target);
            }
        }

        for (byte i = 3; i < 6; i++)
        {
            if (initial[i].Total > 26)
                Consider(CaravanAction.Disband, 0, i, 0, initial);
        }

        var budget = 72;
        for (byte index = 0; index < hand.Count; index++)
        {
            var card = hand[index];
            for (byte i = 0; i < 6; i++)
            {
                var row = rows[i];
                var start = Number(card) ? Math.Max(0, initial[i].Last) : 0;
                for (var j = start; j < Math.Max(1, row.Length); j = Next(row, j))
                {
                    if (--budget < 0)
                        return Result();
                    if (Check(rows, 1, CaravanAction.Play, card, i, j) == CaravanError.None)
                        Consider(CaravanAction.Play, index, i, (byte) j, initial);
                }
            }
        }
        return Result();
    }

    private static int Score(byte[][] rows, byte[][] original, ReadOnlySpan<RowInfo> initial)
    {
        static int Value(int n) => n > 26 ? -12 : n >= 21 ? 44 + (n - 21) * 4 : n;
        var score = 0;
        var open = false;
        var wins = 0;
        for (var i = 0; i < 3; i++)
        {
            var a = rows[i] == original[i] ? initial[i].Total : Inspect(rows[i]).Total;
            var b = rows[i + 3] == original[i + 3] ? initial[i + 3].Total : Inspect(rows[i + 3]).Total;
            score += Value(b) - Value(a);
            var pair = Leader(a, b);
            open |= pair == Unfinished;
            wins += pair == 1 ? 1 : pair == 0 ? -1 : 0;
        }
        return score + wins * (open ? 58 : 5000);
    }
}
