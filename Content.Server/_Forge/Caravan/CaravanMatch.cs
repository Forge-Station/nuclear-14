using Content.Shared._Forge.Caravan;
using Robust.Shared.Random;
using Robust.Shared.Utility;
using static Content.Shared._Forge.Caravan.CaravanRules;

namespace Content.Server._Forge.Caravan;

public sealed class CaravanSeat(EntityUid? mind, EntityUid? actor, string name, ulong deck)
{
    public readonly EntityUid? Mind = mind;
    public EntityUid? Actor = actor;
    public readonly string Name = name;
    public readonly ulong Deck = deck;
    public readonly List<byte> Hand = new(OpeningHand);
    public readonly List<byte> Stock = new(Joker + 1);
    public byte DiscardCount { get; private set; }
    private byte _discardTop = None;
    private bool _faceDown;

    public void Discard(byte card, bool faceDown)
    {
        DiscardCount++;
        _discardTop = card;
        _faceDown = faceDown;
    }

    public byte VisibleTop(bool own) => own || !_faceDown ? _discardTop : None;

    // Count numbers still available to open the three lanes, including those already laid down.
    public int OpeningNumbers { get; private set; }
    public TimeSpan? Deadline;

    public void Deal(IRobustRandom random)
    {
        Stock.Clear();
        DiscardCount = 0;
        _discardTop = None;
        _faceDown = false;
        Hand.Clear();
        OpeningNumbers = 0;
        for (byte i = 0; i <= Joker; i++)
        {
            if (!Contains(Deck, i))
                continue;
            Stock.Add(i);
            if (Number(i))
                OpeningNumbers++;
        }
        random.Shuffle(Stock);
        var needed = 3;
        while (Hand.Count < OpeningHand)
        {
            var card = Stock.Pop();
            Hand.Add(card);
            if (Number(card))
                needed--;
        }

        // Guarantee a legal opening without an unbounded reshuffle loop.
        for (var i = 0; needed > 0 && i < Hand.Count; i++)
        {
            if (Number(Hand[i]))
                continue;
            var index = Stock.FindIndex(Number);
            (Hand[i], Stock[index]) = (Stock[index], Hand[i]);
            needed--;
        }
    }

    public bool Exchange(int index)
    {
        if (Stock.Count == 0)
            return false;
        if (Number(Hand[index]))
        {
            if (OpeningNumbers <= 3)
                return false;
            OpeningNumbers--;
        }
        Replace(index);
        return true;
    }

    public void Replace(int index)
    {
        if (Stock.Count == 0)
            Hand.RemoveAt(index);
        else
            Hand[index] = Stock.Pop();
    }
}

public sealed class CaravanMatch(CaravanSeat first)
{
    public readonly CaravanSeat?[] Seats = [first, null];
    public byte[][] Rows = EmptyBoard();
    public CaravanPhase Phase;
    public int Turn;
    public int Winner = Unfinished;
    public int MoveNumber;
    public bool Resigned;
    public TimeSpan? Deadline => Seats[0]?.Deadline is { } first && Seats[1]?.Deadline is { } second
        ? (first < second ? first : second)
        : Seats[0]?.Deadline ?? Seats[1]?.Deadline;
    public bool Paused => Deadline != null;
    public bool BotTurn => !Paused && Phase is CaravanPhase.Opening or CaravanPhase.Playing &&
        Turn == 1 && Seats[1] is { Mind: null };

    private Action<int, byte>? _discardFromTable;
    private readonly record struct Move(int Seat, CaravanAction Action, byte Card, byte Hand, byte Lane, byte Target);
    private Move _last = new(-1, default, None, 0, 0, 0);

    public int Find(EntityUid mind)
        => Seats[0]?.Mind == mind ? 0 : Seats[1]?.Mind == mind ? 1 : -1;

    public void Start(CaravanSeat second, IRobustRandom random)
    {
        Seats[1] = second;
        Seats[0]!.Deal(random);
        second.Deal(random);
        Phase = CaravanPhase.Opening;
        Turn = random.Next(2);
    }

    public bool TryMove(int side, CaravanRequest request)
    {
        if (Phase is not (CaravanPhase.Opening or CaravanPhase.Playing) || Paused || Turn != side)
            return false;

        var player = Seats[side]!;
        var action = request.Action;
        var index = request.Hand;
        var lane = request.Lane;
        var target = request.Target;
        var card = None;
        if (action != CaravanAction.Disband)
        {
            if (index >= player.Hand.Count)
                return false;
            card = player.Hand[index];
        }

        var opening = Phase == CaravanPhase.Opening;
        if (action == CaravanAction.Discard)
        {
            if (opening && !player.Exchange(index))
                return false;
            player.Discard(card, true);
        }
        else
        {
            if (Check(Rows, side, action, card, lane, target, opening) != CaravanError.None)
                return false;
            Rows = Apply(Rows, action, card, lane, target, side, _discardFromTable ??= DiscardFromTable);
        }

        _last = new Move(side, action, card, index, lane, target);
        if (opening && action == CaravanAction.Discard)
            return true;

        MoveNumber++;
        Turn = 1 - side;
        if (opening)
        {
            player.Hand.RemoveAt(index);
            if (MoveNumber == Rows.Length)
                Phase = CaravanPhase.Playing;
            return true;
        }

        if (card != None)
            player.Replace(index);
        Winner = CaravanRules.Winner(Rows, player.Hand.Count == 0);
        if (Winner != Unfinished)
            Phase = CaravanPhase.Finished;
        return true;
    }

    private void DiscardFromTable(int owner, byte card) => Seats[owner]!.Discard(card, false);

    public CaravanView View(int side, ulong deck, uint revision)
    {
        var me = side >= 0 ? Seats[side] : null;
        var ownMove = me != null && side == _last.Seat;
        var view = new CaravanView(Rows)
        {
            Revision = revision,
            Phase = Phase,
            Seat = side,
            Turn = Turn,
            Winner = Winner,
            MoveNumber = MoveNumber,
            Resigned = Resigned,
            Paused = Paused,
            ReserveNumbers = Phase == CaravanPhase.Opening && me is { OpeningNumbers: <= 3 },
            Deck = deck,
            Hand = me?.Hand.ToArray() ?? [],
            LastSeat = _last.Seat,
            LastAction = _last.Action,
            LastCard = ownMove || _last.Action == CaravanAction.Play ? _last.Card : None,
            LastLane = _last.Action == CaravanAction.Discard ? (byte) 0 : _last.Lane,
            LastTarget = _last.Action == CaravanAction.Play ? _last.Target : (byte) 0,
            LastIndex = ownMove ? _last.Hand : None,
        };
        for (var i = 0; i < 2; i++)
        {
            var seat = Seats[i];
            view.Names[i] = seat?.Name ?? string.Empty;
            if (seat == null)
                continue;
            if (seat.Mind == null)
                view.Bot = i;
            view.HandCounts[i] = seat.Hand.Count;
            view.Remaining[i] = seat.Stock.Count;
            view.DiscardCounts[i] = seat.DiscardCount;
            view.DiscardTops[i] = seat.VisibleTop(i == side);
        }
        return view;
    }
}
