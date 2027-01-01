using System.Threading;
using Content.Server.Popups;
using Content.Shared._Forge.Caravan;
using Content.Shared.ActionBlocker;
using Content.Shared.Ghost;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Timer = Robust.Shared.Timing.Timer;

namespace Content.Server._Forge.Caravan;

public sealed partial class CaravanSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private SharedMindSystem _minds = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private IGameTiming _time = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;

    private const CaravanUiKey Key = CaravanUiKey.Key;
    private const int BotMovesPerTick = 4;
    private readonly Queue<(EntityUid Table, CancellationToken Token)> _bots = new();
    private ulong StandardDeck => _prototypes.Index(CaravanDeckPrototype.Standard).Mask;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CaravanTableComponent, ActivatableUIOpenAttemptEvent>(OnActivate);
        SubscribeLocalEvent<CaravanTableComponent, BoundUserInterfaceMessageAttempt>(OnAttempt);
        SubscribeLocalEvent<CaravanTableComponent, EntGotInsertedIntoContainerMessage>(OnPacked);
        SubscribeLocalEvent<CaravanTableComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<PlayerDetachedEvent>(OnDetached);
        SubscribeNetworkEvent<CaravanWatchEvent>(OnWatch);
        Subs.BuiEvents<CaravanTableComponent>(Key, subs =>
        {
            subs.Event<CaravanRequest>(OnRequest);
            subs.Event<BoundUIClosedEvent>(OnClose);
        });
    }

    private void OnActivate(EntityUid uid, CaravanTableComponent table, ActivatableUIOpenAttemptEvent ev)
    {
        if (_containers.IsEntityInContainer(uid))
        {
            _popup.PopupEntity(Loc.GetString("caravan-place-kit"), uid, ev.User);
            ev.Cancel();
        }
    }

    private readonly record struct Viewer(EntityUid Actor, EntityUid Mind, bool Ghost)
    {
        // A ghost visiting from a player's body still shares that player's mind.
        public int Side(CaravanMatch? game) => Ghost ? -1 : game?.Find(Mind) ?? -1;
    }

    private bool TryGetViewer(EntityUid actor, out Viewer viewer)
    {
        viewer = default;
        if (!_minds.TryGetMind(actor, out var mind, out _))
            return false;

        viewer = new Viewer(actor, mind, HasComp<GhostComponent>(actor));
        return viewer.Ghost || _blocker.CanComplexInteract(actor);
    }

    private bool HasRoom(EntityUid uid, CaravanTableComponent table, Viewer viewer)
    {
        var spectatorSlots = table.MaxSpectators;
        var free = 2 + table.MaxSpectators;
        var game = table.Match;
        if (game != null)
        {
            foreach (var seat in game.Seats)
            {
                if (seat != null && (viewer.Ghost || seat.Mind != viewer.Mind))
                    free--;
            }
        }

        // A returning player's UI opens before the Open request reattaches their seat.
        // Count seated minds only once, even during that interval.
        foreach (var actor in _ui.GetActors(uid, Key))
        {
            if (HasComp<GhostComponent>(actor))
                spectatorSlots--;
            else if (game != null && _minds.TryGetMind(actor, out var mind, out _) && game.Find(mind) >= 0)
                continue;
            free--;
        }
        // Ghosts can watch the lobby, but must leave both player slots available.
        return free > 0 && (!viewer.Ghost || spectatorSlots > 0);
    }

    private bool CanReachKit(EntityUid uid, EntityUid actor)
        => !_containers.IsEntityInContainer(uid) &&
           _interaction.InRangeUnobstructed(actor, uid, _ui.GetUiRange(uid, Key));

    private EntityUid? FindOpenKit(EntityUid actor)
    {
        foreach (var (uid, key) in _ui.GetActorUis(actor))
        {
            if (Equals(key, Key))
                return uid;
        }
        return null;
    }

    private void OnAttempt(Entity<CaravanTableComponent> table, ref BoundUserInterfaceMessageAttempt ev)
    {
        if (!Equals(ev.UiKey, Key) || ev.Message is not OpenBoundInterfaceMessage)
            return;

        if (!TryGetViewer(ev.Actor, out var viewer) || !CanReachKit(table.Owner, ev.Actor) ||
            FindOpenKit(ev.Actor) != null)
        {
            ev.Cancel();
            return;
        }

        if (!HasRoom(table.Owner, table.Comp, viewer))
        {
            ev.Cancel();
            _popup.PopupEntity(Loc.GetString("caravan-no-space"), table.Owner, ev.Actor);
        }
    }

    private void OnWatch(CaravanWatchEvent ev, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } actor || !HasComp<GhostComponent>(actor) ||
            !TryGetEntity(ev.Table, out var uid) || !TryComp<CaravanTableComponent>(uid, out var table))
            return;

        OnRequest(uid.Value, table, new CaravanRequest(CaravanAction.Open) { Actor = actor });
    }

    private void OnRequest(EntityUid uid, CaravanTableComponent table, CaravanRequest msg)
    {
        var actor = msg.Actor;
        if (!_ui.IsUiOpen(uid, Key, actor) || !TryGetViewer(actor, out var viewer))
            return;
        if (viewer.Ghost && msg.Action != CaravanAction.Open)
            return;

        if (!EnsureComp<CaravanProfileComponent>(viewer.Mind, out var profile))
            profile.Deck = StandardDeck;

        if (_time.CurTime - profile.WindowStart >= TimeSpan.FromSeconds(1))
        {
            profile.WindowStart = _time.CurTime;
            profile.Requests = 0;
        }
        if (++profile.Requests > 12)
        {
            if (msg.Action == CaravanAction.Open)
                _ui.CloseUi(uid, Key, actor);
            return;
        }
        if (!CanReachKit(uid, actor))
        {
            _ui.CloseUi(uid, Key, actor);
            return;
        }

        var game = table.Match;
        var side = viewer.Side(game);
        var seat = side < 0 ? null : game!.Seats[side];

        // Request the initial snapshot from the client after Open, when its window actually exists.
        if (msg.Action == CaravanAction.Open && seat is { Deadline: not null })
        {
            seat.Actor = actor;
            seat.Deadline = null;
            Changed(uid, table);
            return;
        }
        if (msg.Action == CaravanAction.Open || msg.Revision != table.Revision)
        {
            Send(uid, table, viewer);
            return;
        }

        if (msg.Action == CaravanAction.Save && CaravanRules.ValidDeck(msg.Deck) && seat == null)
        {
            profile.Deck = msg.Deck;
            Send(uid, table, viewer);
            return;
        }

        if (msg.Action is CaravanAction.Ready or CaravanAction.Bot)
        {
            Join(uid, table, viewer, profile, msg);
            return;
        }

        if (game == null || seat == null || seat.Actor != actor)
            return;
        if (msg.Action == CaravanAction.Leave && game.Phase == CaravanPhase.Lobby)
        {
            Clear(uid, table);
        }
        else if (msg.Action == CaravanAction.Leave && game.Phase is CaravanPhase.Playing or CaravanPhase.Opening)
        {
            game.Winner = 1 - side;
            game.Phase = CaravanPhase.Finished;
            game.Resigned = true;
        }
        else if (!game.TryMove(side, msg))
            return;

        Changed(uid, table);
    }

    private void Join(EntityUid uid, CaravanTableComponent table, Viewer viewer, CaravanProfileComponent profile,
        CaravanRequest msg)
    {
        if (profile.Table is { } playing && playing != uid)
        {
            _popup.PopupEntity(Loc.GetString("caravan-already-playing"), uid, viewer.Actor);
            return;
        }

        var game = table.Match;
        var bot = msg.Action == CaravanAction.Bot;
        if (profile.Table != null || viewer.Side(game) >= 0 || !CaravanRules.ValidDeck(msg.Deck) ||
            game is { Phase: not CaravanPhase.Lobby } || bot && (!table.AllowBot || game != null))
        {
            Send(uid, table, viewer);
            return;
        }
        if (bot && !HasRoom(uid, table, viewer))
        {
            _popup.PopupEntity(Loc.GetString("caravan-no-space"), uid, viewer.Actor);
            return;
        }

        profile.Deck = msg.Deck;
        profile.Table = uid;
        var player = new CaravanSeat(viewer.Mind, viewer.Actor, Identity.Name(viewer.Actor, EntityManager), msg.Deck);
        if (game != null)
            game.Start(player, _random);
        else
        {
            table.Match = new CaravanMatch(player);
            if (bot)
                table.Match.Start(new CaravanSeat(null, null, string.Empty, StandardDeck), _random);
        }
        if (table.Match is { Phase: CaravanPhase.Opening })
            EnsureComp<CaravanInPlayComponent>(uid);
        Changed(uid, table);
    }

    private void Send(EntityUid uid, CaravanTableComponent table, Viewer viewer)
    {
        var game = table.Match;
        var side = viewer.Side(game);
        if (side >= 0 && game!.Seats[side]!.Actor != viewer.Actor)
            side = -1;
        var deck = viewer.Ghost ? 0UL : CompOrNull<CaravanProfileComponent>(viewer.Mind)?.Deck ?? StandardDeck;
        var view = game?.View(side, deck, table.Revision) ??
            new CaravanView { Revision = table.Revision, Deck = deck };
        view.SpectatorOnly = viewer.Ghost;
        view.BotAllowed = !viewer.Ghost && game == null && table.AllowBot;
        view.Table = GetNetEntity(uid);
        RaiseNetworkEvent(view, viewer.Actor);
    }

    private void Changed(EntityUid uid, CaravanTableComponent table)
    {
        table.Revision++;
        foreach (var actor in _ui.GetActors(uid, Key))
        {
            if (TryGetViewer(actor, out var viewer))
                Send(uid, table, viewer);
        }

        // Each client keeps its own result. No seat or timer should survive the final snapshot.
        if (table.Match is { Phase: CaravanPhase.Finished })
        {
            Clear(uid, table);
            return;
        }

        // An idle match has no work. Only a pending bot turn or a disconnected seat needs a timer.
        CancelTimer(table);
        if (table.Match is { } game && (game.Paused || game.BotTurn))
            Schedule(uid, table, game.Deadline);
    }

    private void Schedule(EntityUid uid, CaravanTableComponent table, TimeSpan? timeout)
    {
        table.Pending = new CancellationTokenSource();
        var token = table.Pending.Token;
        if (timeout is { } deadline)
        {
            var delay = deadline > _time.CurTime ? deadline - _time.CurTime : TimeSpan.Zero;
            Timer.Spawn(delay, () => Pack(uid, table), token);
        }
        else
            Timer.Spawn(950, () => _bots.Enqueue((uid, token)), token);
    }

    // Only completed delays enter this queue. Never scan tables or reschedule from inside a timer.
    public override void Update(float frameTime)
    {
        for (var i = 0; i < BotMovesPerTick && _bots.TryDequeue(out var pending); i++)
        {
            if (pending.Token.IsCancellationRequested ||
                !TryComp<CaravanTableComponent>(pending.Table, out var table) ||
                table.Match is not { BotTurn: true } game)
                continue;

            var hand = game.Seats[1]!.Hand;
            var move = game.Phase == CaravanPhase.Opening
                ? CaravanBot.OpenLane(game.Rows, hand)
                : CaravanBot.Choose(game.Rows, hand);
            if (game.TryMove(1, move))
                Changed(pending.Table, table);
        }
    }

    private void OnDetached(PlayerDetachedEvent ev)
    {
        if (FindOpenKit(ev.Entity) is { } uid)
            _ui.CloseUi(uid, Key, ev.Entity);
    }

    private void OnClose(EntityUid uid, CaravanTableComponent table, BoundUIClosedEvent ev)
    {
        if (table.Match is not { } game || TerminatingOrDeleted(uid))
            return;
        foreach (var seat in game.Seats)
        {
            if (seat == null || seat.Actor != ev.Actor)
                continue;
            if (game.Phase == CaravanPhase.Lobby)
                Clear(uid, table);
            else
            {
                seat.Actor = null;
                seat.Deadline = _time.CurTime + table.ReturnTime;
            }
            Changed(uid, table);
            return;
        }
    }

    private static void CancelTimer(CaravanTableComponent table)
    {
        table.Pending?.Cancel();
        table.Pending?.Dispose();
        table.Pending = null;
    }

    private void Clear(EntityUid uid, CaravanTableComponent table)
    {
        CancelTimer(table);
        if (table.Match == null)
            return;

        foreach (var seat in table.Match.Seats)
        {
            if (seat?.Mind is { } mind &&
                TryComp<CaravanProfileComponent>(mind, out var profile) && profile.Table == uid)
                profile.Table = null;
        }
        table.Match = null;
        if (!TerminatingOrDeleted(uid))
            RemComp<CaravanInPlayComponent>(uid);
    }

    private void OnPacked(Entity<CaravanTableComponent> ent, ref EntGotInsertedIntoContainerMessage args)
        => Pack(ent.Owner, ent.Comp);

    private void Pack(EntityUid uid, CaravanTableComponent table)
    {
        Clear(uid, table);
        table.Revision++;
        _ui.CloseUi(uid, Key);
    }

    private void OnShutdown(EntityUid uid, CaravanTableComponent table, ComponentShutdown args)
        => Clear(uid, table);
}
