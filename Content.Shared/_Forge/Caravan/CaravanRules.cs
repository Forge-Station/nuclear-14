using System.Numerics;

namespace Content.Shared._Forge.Caravan;

public enum CaravanError
{
    None,
    Target,
    Own,
    Last,
    Rank,
    Higher,
    Lower,
    Full,
    Opening,
}

/// <summary>
/// A row contains numbers (including aces), each immediately followed by its attached faces.
/// Indices refer to the unmodified board. Replacing rows keeps previews and old views independent.
/// </summary>
public static class CaravanRules
{
    public const byte None = byte.MaxValue;
    public const byte Joker = 52;
    public const int Minimum = 30;
    public const int OpeningHand = 8;
    public const ulong FullDeck = (1UL << 53) - 1;
    public const int Unfinished = -1;
    public const int Tie = 2;
    public static readonly string[] Ranks = ["A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K"];

    // Only attached faces can cross the table. Tag those cards in the row itself so two
    // identical kings on the same number still return to their respective decks.
    private const byte OpposingDeck = 1 << 6;
    public static byte CardId(byte tableCard) => (byte) (tableCard & ~OpposingDeck);
    public static int CardOwner(int lane, byte tableCard) =>
        (tableCard & OpposingDeck) == 0 ? lane / 3 : 1 - lane / 3;

    public static byte[][] EmptyBoard() => [[], [], [], [], [], []];
    public static int Rank(byte card) => card == Joker ? 14 : card % 13 + 1;
    public static int Suit(byte card) => card / 13;
    public static bool Number(byte card) => card < Joker && Rank(card) <= 10;
    public static bool ValidDeck(ulong deck) => (deck & ~FullDeck) == 0 && BitOperations.PopCount(deck) >= Minimum;
    public static bool Contains(ulong deck, byte card) => (deck & (1UL << card)) != 0;

    public static ulong RankMask(int rank)
        => ((1UL << 39) | (1UL << 26) | (1UL << 13) | 1UL) << (rank - 1);

    public readonly record struct RowInfo(int Total, int Last, int Suit, int Direction);

    public static RowInfo Inspect(byte[] row)
    {
        var total = 0;
        var last = -1;
        var suit = -1;
        var direction = 0;
        var points = 0;
        for (var i = 0; i < row.Length; i++)
        {
            var c = CardId(row[i]);
            if (Number(c))
            {
                total += points;
                points = Rank(c);
                direction = last < 0 ? 0 : Math.Sign(points - Rank(row[last]));
                suit = Suit(c);
                last = i;
            }
            else if (Rank(c) == 13)
                points *= 2;
            else if (Rank(c) == 12)
            {
                direction = -direction;
                suit = Suit(c);
            }
        }
        return new RowInfo(total + points, last, suit, direction);
    }

    public static int Next(byte[] row, int i)
    {
        i++;
        while (i < row.Length && !Number(row[i]))
            i++;
        return i;
    }

    public static int Leader(int first, int second)
    {
        var a = first is >= 21 and <= 26 ? first : 0;
        var b = second is >= 21 and <= 26 ? second : 0;
        return a == b ? Unfinished : a > b ? 0 : 1;
    }

    public static int Winner(byte[][] rows, bool exhausted = false)
    {
        var score = 0;
        for (var i = 0; i < 3; i++)
        {
            var won = Leader(Inspect(rows[i]).Total, Inspect(rows[i + 3]).Total);
            if (won == Unfinished && !exhausted)
                return Unfinished;
            score += won == 0 ? 1 : won == 1 ? -1 : 0;
        }
        return score == 0 ? Tie : score > 0 ? 0 : 1;
    }

    public static CaravanError Check(byte[][] rows, int seat, CaravanAction action, byte card, int lane, int target,
        bool opening = false)
    {
        if ((uint) lane >= 6 || (uint) seat >= 2)
            return CaravanError.Target;

        var row = rows[lane];
        if (opening && (action != CaravanAction.Play || !Number(card) || row.Length != 0))
            return CaravanError.Opening;
        if (action == CaravanAction.Disband)
            return lane / 3 == seat && row.Length != 0 ? CaravanError.None : CaravanError.Own;
        if (action != CaravanAction.Play || card > Joker)
            return CaravanError.Target;

        if (Number(card))
        {
            if (lane / 3 != seat)
                return CaravanError.Own;
            if (row.Length == 0)
                return target == 0 ? CaravanError.None : CaravanError.Target;
            var info = Inspect(row);
            if (target != info.Last)
                return CaravanError.Last;
            var step = Math.Sign(Rank(card) - Rank(row[target]));
            if (step == 0)
                return CaravanError.Rank;
            if (info.Direction != 0 && step != info.Direction && Suit(card) != info.Suit)
                return info.Direction > 0 ? CaravanError.Higher : CaravanError.Lower;
            return CaravanError.None;
        }

        if ((uint) target >= row.Length || !Number(row[target]))
            return CaravanError.Target;
        var next = Next(row, target);
        if (next - target >= 4)
            return CaravanError.Full;
        if (Rank(card) == 12 && next != row.Length)
            return CaravanError.Last;
        return CaravanError.None;
    }

    public static bool Removes(byte played, byte anchor, byte candidate)
        => played == Joker && (Rank(anchor) == 1 ? Suit(anchor) == Suit(candidate) : Rank(anchor) == Rank(candidate));

    // Call only after Check. Snapshots can keep the previous board because rows are replaced, never edited.
    public static byte[][] Apply(byte[][] rows, CaravanAction action, byte card, int lane, int target,
        int? seat = null, Action<int, byte>? discard = null)
    {
        var result = (byte[][]) rows.Clone();
        ApplyToBoard(result, action, card, lane, target, seat ?? lane / 3, discard);
        return result;
    }

    // The bot reuses a temporary board across candidate moves.
    public static void ApplyToBoard(byte[][] rows, CaravanAction action, byte card, int lane, int target,
        int seat, Action<int, byte>? discard = null)
    {
        void Collect(int rowIndex, int start, int end)
        {
            if (discard == null)
                return;
            for (var i = start; i < end; i++)
            {
                var old = rows[rowIndex][i];
                discard(CardOwner(rowIndex, old), CardId(old));
            }
        }

        var row = rows[lane];
        if (action == CaravanAction.Disband)
        {
            Collect(lane, 0, row.Length);
            rows[lane] = [];
            return;
        }
        if (Number(card))
        {
            rows[lane] = [.. row, card];
            return;
        }

        var attached = seat != lane / 3 ? (byte) (card | OpposingDeck) : card;
        if (card != Joker)
        {
            var end = Next(row, target);
            if (Rank(card) == 11)
            {
                Collect(lane, target, end);
                discard?.Invoke(seat, card);
                rows[lane] = [.. row.AsSpan(0, target), .. row.AsSpan(end)];
            }
            else
                rows[lane] = [.. row.AsSpan(0, end), attached, .. row.AsSpan(end)];
            return;
        }

        // Two decks bound the number of cards on the table. Copy only rows affected by the joker.
        var kept = new byte[2 * (Joker + 1)];
        var anchor = row[target];
        for (var i = 0; i < rows.Length; i++)
        {
            var old = rows[i];
            var count = 0;
            for (var j = 0; j < old.Length;)
            {
                var end = Next(old, j);
                var isTarget = i == lane && j == target;
                if (!isTarget && Removes(card, anchor, old[j]))
                    Collect(i, j, end);
                else
                {
                    old.AsSpan(j, end - j).CopyTo(kept.AsSpan(count));
                    count += end - j;
                    if (isTarget)
                        kept[count++] = attached;
                }
                j = end;
            }
            if (i == lane || count != old.Length)
                rows[i] = kept[..count];
        }
    }
}
