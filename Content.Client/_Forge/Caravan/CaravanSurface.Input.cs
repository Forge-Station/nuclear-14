using Content.Shared._Forge.Caravan;
using Robust.Shared.Timing;
using static Content.Shared._Forge.Caravan.CaravanRules;

namespace Content.Client._Forge.Caravan;

public sealed partial class CaravanSurface
{
    private sealed record Flight(CaravanView Result, TimeSpan Started, UIBox2 From, UIBox2 To, byte Card,
        float Tilt, float Travel, float StartTilt)
    {
        public readonly List<Removal> Removed = new();
        public bool Jack => Result.LastAction == CaravanAction.Play && Rank(Card) == 11;
        public bool Sweeping;
        public float Duration => Travel + (Removed.Count == 0 ? 0 : MarkTime + SweepTime);
    }

    private CaravanView? _queuedView;
    private Flight? _flight;
    private const float FlightTime = 0.53f;
    private int _detail = -1;
    private int _page;

    private static bool IsNextMove(CaravanView before, CaravanView after)
    {
        if (after.MoveNumber == before.MoveNumber + 1)
            return true;

        // An opening exchange draws a replacement without advancing the turn.
        var seat = after.LastSeat;
        return before.Phase == CaravanPhase.Opening && after.Phase == CaravanPhase.Opening &&
            before.Seat == after.Seat && before.MoveNumber == after.MoveNumber &&
            after.LastAction == CaravanAction.Discard && seat is 0 or 1 &&
            after.Remaining[seat] < before.Remaining[seat];
    }

    private CaravanView? AnimatingView => _flight?.Result ?? _landing?.Result;
    private CaravanView? PlayerResult => _ready && (_queuedView ?? AnimatingView ?? _view) is
        { Phase: CaravanPhase.Finished, Seat: >= 0 } result ? result : null;

    private void RequestView()
    {
        _ready = false;
        _retryAt = _time.RealTime + TimeSpan.FromSeconds(2);
        Send(CaravanAction.Open);
    }

    public void SetView(CaravanView view)
    {
        // Another game can start before our last card lands. Players dismiss their own
        // result and request the live state then. Spectators keep following the table.
        if (PlayerResult != null)
            return;

        // A bot can reply before the previous cards have reached the discard pile.
        // Keep only the next move. Pause, reconnect and other state changes still take precedence.
        if (AnimatingView is { } result)
        {
            if (view.Seat == result.Seat && !view.Paused && !view.Resigned)
            {
                if (view.Revision == result.Revision)
                    return;
                if (IsNextMove(result, view))
                {
                    _queuedView = view;
                    return;
                }
            }
            _queuedView = null;
            Accept(result);
        }

        StopDrag();
        if (!_ready || _help || _view.Phase is not (CaravanPhase.Opening or CaravanPhase.Playing) ||
            view.LastSeat < 0 || view.Paused || !IsNextMove(_view, view))
        {
            Accept(view);
            return;
        }

        if (_landing is not { } drop || view.LastSeat != _view.Seat || view.LastAction != _mode ||
            view.LastIndex != _selected || view.LastLane != Math.Max(0, _lane) || view.LastTarget != _target)
        {
            StartFlight(view);
            return;
        }

        // Keep the cursor-to-table motion running on its original clock.
        if (_mode == CaravanAction.Discard)
        {
            PlayCardSound(DiscardSound);
            Accept(view, drop.Motion);
        }
        else
            drop.Result = view;
    }

    private void StartFlight(CaravanView view, bool landed = false)
    {
        var cards = _view.HandCounts[view.LastSeat];
        var (source, startTilt) = HandSlot(PlayedSlot(view, cards), cards, view.LastSeat == South);
        var travel = view.LastAction switch
        {
            CaravanAction.Discard => view.MoveNumber == _view.MoveNumber ? 0.78f : 1.05f,
            CaravanAction.Disband => 0f,
            _ => FlightTime,
        };
        var card = view.LastCard == None ? Back : view.LastCard;
        var (to, tilt) = view.LastAction == CaravanAction.Play
            ? Destination(view.LastLane, view.LastTarget, card)
            : DiscardSlot(view.LastSeat, view.DiscardCounts[view.LastSeat]);
        _landing = null;
        _detail = -1;
        _flight = new Flight(view, _time.CurTime, source, to, card, tilt, landed ? 0 : travel, startTilt);
        Rebuild();
        if (_flight.Duration == 0)
            FinishFlight();
        else
            StartFlightSound(view);
    }

    private void Accept(CaravanView view, Motion? discardMotion = null)
    {
        _discardMotion = discardMotion;
        if (_flight is { Result.LastAction: CaravanAction.Play, Travel: > 0, Sweeping: false })
            PlayCardSound(PlaceSound);
        _flight = null;
        if (!_ready || _draft == _view.Deck || view.Seat >= 0)
            _draft = view.Deck;
        if (view.Phase != CaravanPhase.Finished)
            _resultBanner = null;
        var previous = _view;
        _view = view;
        // Index each snapshot once. Layout and hover share the same number groups.
        for (var lane = 0; lane < view.Rows.Length; lane++)
        {
            var row = view.Rows[lane];
            _rows[lane] = Inspect(row);
            _numbers[lane].Clear();
            for (var i = 0; i < row.Length; i = Next(row, i))
                _numbers[lane].Add(i);
        }
        AnimateHands(previous);
        _ready = true;
        ResetChoice();
        Rebuild();
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (_landing is { } drop)
        {
            var age = (_time.CurTime - drop.Motion.Start).TotalSeconds;
            if (drop.Result is { } result && age >= drop.Motion.Duration)
            {
                PlayCardSound(PlaceSound);
                // A jack or joker can still trigger a sweep after it lands.
                StartFlight(result, landed: true);
            }
            else if (age >= 2 && !drop.SyncRequested)
            {
                // Ask once for the current table if the server throttled the move.
                // Keep the card in place until the server confirms or rejects it.
                drop.SyncRequested = true;
                Send(CaravanAction.Open);
            }
            else if (age >= 4)
            {
                // Both requests can be blocked while the player is stunned.
                ResetChoice();
                _ready = false;
                _retryAt = null;
                Rebuild();
            }
            return;
        }
        if (!_ready && _retryAt != null && _time.RealTime >= _retryAt)
        {
            _retryAt = null;
            Rebuild();
        }
        if (_flight is not { } flight)
            return;
        var elapsed = (_time.CurTime - flight.Started).TotalSeconds;
        if (!flight.Sweeping && flight.Removed.Count > 0 && elapsed >= flight.Travel + MarkTime)
        {
            flight.Sweeping = true;
            PlayCardSound(SweepSound);
        }
        if (elapsed < flight.Duration)
            return;

        FinishFlight();
    }

    private void FinishFlight()
    {
        Accept(_flight!.Result);
        if (_queuedView is { } next)
        {
            _queuedView = null;
            SetView(next);
        }
    }

    private void ResetChoice(int selected = -1, CaravanAction mode = CaravanAction.Play)
    {
        _landing = null;
        _resign = false;
        _detail = -1;
        _selected = selected;
        _lane = -1;
        _target = 0;
        _mode = mode;
        _error = null;
    }

    private void Cancel()
    {
        if (_help)
            _help = false;
        else if (_detail >= 0)
            _detail = -1;
        else
            ResetChoice();
    }

    private string? DiscardError(byte card)
    {
        if (!Opening)
            return null;
        if (_view.Remaining[South] == 0)
            return "empty-stock";
        return _view.ReserveNumbers && Number(card) ? "reserve" : null;
    }

    private void Discard() => ResetChoice(_selected,
        _mode == CaravanAction.Discard ? CaravanAction.Play : CaravanAction.Discard);

    private void Disband() => ResetChoice(mode:
        _mode == CaravanAction.Disband ? CaravanAction.Play : CaravanAction.Disband);

    private void ShowDetail(int lane)
    {
        _detail = lane;
        _page = 0;
    }

    private bool TryAim(Hit hit)
    {
        if (!MyTurn || _resign || _mode == CaravanAction.Discard)
            return false;
        if (hit.Area && _mode == CaravanAction.Play && (Selected == None || !Opening && !Number(Selected)))
            return false;
        var lane = hit.Lane;
        if (Selected == None && _mode == CaravanAction.Play)
        {
            ShowDetail(lane);
            return false;
        }
        var target = PlayTarget(hit, Selected, _mode);
        var error = Check(_view.Rows, _view.Seat, _mode, Selected, lane, target, Opening);
        _detail = -1;
        if (error != CaravanError.None)
        {
            _lane = -1;
            _error = L("error-" + error.ToString().ToLowerInvariant());
            return false;
        }
        _lane = lane;
        _target = target;
        return true;
    }

    private void Send(CaravanAction action)
    {
        var request = new CaravanRequest(action, _view.Revision, (byte) Math.Max(0, _selected),
            (byte) Math.Max(0, _lane), (byte) _target, _draft);
        Requested?.Invoke(request);
    }
}
