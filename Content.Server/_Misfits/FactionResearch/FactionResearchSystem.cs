// #Forge-Change-Start
using Content.Server.Cargo.Components;
using Content.Server.Popups;
using Content.Server.Power.Components;
using Content.Shared._Misfits.FactionResearch;
using Content.Shared._Misfits.FactionResearch.Components;
using Content.Shared._Misfits.FactionResearch.Prototypes;
using Content.Shared.Mind.Components;
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;
using Content.Shared.Storage;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
// #Forge-Change-End

namespace Content.Server._Misfits.FactionResearch;

public sealed partial class FactionResearchSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    // #Forge-Change-Start
    [Dependency] private SharedStorageSystem _storage = default!;
    private static readonly SoundPathSpecifier FaxSound = new("/Audio/Machines/printer.ogg");
    private readonly HashSet<EntityUid> _uiUpdates = new();
    private readonly Dictionary<(ProtoId<DepartmentPrototype> Faction, string Group), int> _startingTiers = new();
    // #Forge-Change-End

    public override void Initialize()
    {
        base.Initialize();

        // #Forge-Change-Start
        CacheStartingTiers();
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
        SubscribeLocalEvent<FactionResearchComponent, BoundUIOpenedEvent>(OnUiOpened);
        SubscribeLocalEvent<UserInterfaceUserComponent, RoleAddedEvent>(OnActorRoleChanged);
        SubscribeLocalEvent<UserInterfaceUserComponent, RoleRemovedEvent>(OnActorRoleChanged);
        SubscribeLocalEvent<UserInterfaceUserComponent, MindAddedMessage>(OnActorMindChanged);
        SubscribeLocalEvent<UserInterfaceUserComponent, MindRemovedMessage>(OnActorMindChanged);
        SubscribeNetworkEvent<FactionResearchRequestStateMessage>(OnRequestState);
        SubscribeLocalEvent<FactionResearchComponent, FactionResearchOpenStorageMessage>(OnOpenStorage);
        SubscribeLocalEvent<FactionResearchComponent, EntInsertedIntoContainerMessage>(OnStorageChanged);
        SubscribeLocalEvent<FactionResearchComponent, EntRemovedFromContainerMessage>(OnStorageChanged);
        // #Forge-Change-End
        SubscribeLocalEvent<FactionResearchComponent, FactionResearchPrintMessage>(OnPrint);
        SubscribeLocalEvent<FactionResearchComponent, FactionResearchConvertMessage>(OnConvert);
        SubscribeLocalEvent<FactionResearchComponent, FactionResearchWithdrawDiskMessage>(OnWithdrawDisk);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<FactionPointSourceComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var source, out var xform))
        {
            if (now < source.NextUpdateTime)
                continue;

            source.NextUpdateTime = now + TimeSpan.FromSeconds(1);

            if (!source.Active)
                continue;

            if (!TryComp<ApcPowerReceiverComponent>(uid, out var power) || !power.Powered)
                continue;

            if (!TryFindBench(xform, source.Radius, out var bench))
                continue;

            if (!TryComp<FactionResearchComponent>(bench, out var research))
                continue;

            research.Points[source.Faction] = GetPoints(research, source.Faction) + source.PointsPerSecond;
            _uiUpdates.Add(bench); // #Forge-Change
        }

        // #Forge-Change-Start
        foreach (var bench in _uiUpdates)
        {
            if (!TryComp<FactionResearchComponent>(bench, out var research))
                continue;

            foreach (var user in _ui.GetActors(bench, FactionResearchUiKey.Key))
                SendState(bench, research, user);
        }
        _uiUpdates.Clear();
        // #Forge-Change-End
    }

    private bool TryFindBench(TransformComponent sourceXform, float radius, out EntityUid bench)
    {
        bench = default;

        var sourcePos = sourceXform.WorldPosition;
        var query = EntityQueryEnumerator<FactionResearchComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID != sourceXform.MapID)
                continue;

            if ((xform.WorldPosition - sourcePos).Length() > radius)
                continue;

            bench = uid;
            return true;
        }

        return false;
    }

    private int GetPoints(FactionResearchComponent research, ProtoId<DepartmentPrototype> faction)
    {
        return research.Points.GetValueOrDefault(faction, 0);
    }

    // #Forge-Change-Start
    private ProtoId<DepartmentPrototype>? GetUserFaction(EntityUid user)
    {
        // Taking over a spawned faction body retains the previous job on the player's mind.
        if (TryComp<FactionResearchAffiliationComponent>(user, out var affiliation))
            return affiliation.Faction;

        if (TryComp<MindContainerComponent>(user, out var mindContainer)
            && _jobs.MindTryGetJob(mindContainer.Mind, out _, out var job)
            && _jobs.TryGetDepartment(job.ID, out var department))
        {
            return department.ID;
        }

        return null;
    }

    private void OnActorRoleChanged(EntityUid uid, UserInterfaceUserComponent actor, RoleEvent args)
    {
        QueueActorUpdates(actor);
    }

    private void OnActorMindChanged(EntityUid uid, UserInterfaceUserComponent actor, MindEvent args)
    {
        QueueActorUpdates(actor);
    }

    private void QueueActorUpdates(UserInterfaceUserComponent actor)
    {
        foreach (var (bench, keys) in actor.OpenInterfaces)
        {
            if (keys.Contains(FactionResearchUiKey.Key))
                _uiUpdates.Add(bench);
        }
    }

    private void OnUiOpened(EntityUid uid, FactionResearchComponent component, BoundUIOpenedEvent args)
    {
        if (Equals(args.UiKey, FactionResearchUiKey.Key))
            _ui.SetUiState(uid, FactionResearchUiKey.Key, new FactionResearchViewReadyState());
    }

    private void OnRequestState(FactionResearchRequestStateMessage message, EntitySessionEventArgs args)
    {
        // Observers may read an open window even when they cannot perform workbench actions.
        if (args.SenderSession.AttachedEntity is not { } viewer
            || !TryGetEntity(message.Bench, out var bench)
            || bench is not { } uid
            || !HasComp<FactionResearchComponent>(uid)
            || !_ui.IsUiOpen(uid, FactionResearchUiKey.Key, viewer))
            return;

        _uiUpdates.Add(uid);
    }

    private void SendState(EntityUid uid, FactionResearchComponent component, EntityUid user)
    {
        RaiseNetworkEvent(BuildResearchState(uid, component, user), user);
    }

    private void OnStorageChanged(EntityUid uid, FactionResearchComponent component, ContainerModifiedMessage args)
    {
        if (TryComp<StorageComponent>(uid, out var storage) && args.Container == storage.Container)
            _uiUpdates.Add(uid);
    }

    private void OnOpenStorage(
        EntityUid uid,
        FactionResearchComponent component,
        FactionResearchOpenStorageMessage args)
    {
        if (_ui.IsUiOpen(uid, StorageComponent.StorageUiKey.Key, args.Actor))
            return;

        _ui.CloseUserUis<StorageComponent.StorageUiKey>(args.Actor);
        _storage.OpenStorageUI(uid, args.Actor, silent: false);
    }
    // #Forge-Change-End

    private void OnPrint(EntityUid uid, FactionResearchComponent component, FactionResearchPrintMessage args)
    {
        var faction = GetUserFaction(args.Actor);
        if (faction == null)
            return;

        if (!_proto.TryIndex(args.PrintId, out FactionResearchPrintPrototype? print))
            return;

        if (print.Faction != faction.Value)
            return;

        var learned = print.RandomSheet == null && component.LearnedPrints.Contains(print.ID);

        if (learned && _timing.CurTime < component.NextPrint)
            return;

        if (!learned)
        {
            if (!IsTierUnlocked(component, print))
                return;

            var points = GetPoints(component, faction.Value);
            if (points < print.Cost)
                return;

            component.Points[faction.Value] = points - print.Cost;
        }

        if (print.RandomSheet is { } sheetConfig)
        {
            if (_proto.TryIndex(sheetConfig, out RandomResearchSheetPrototype? pool) && pool.Sheet is { } sheet)
            {
                SpawnAttachedTo(sheet, Transform(uid).Coordinates);
                _audio.PlayPvs(FaxSound, uid);
            }
        }
        else if (print.Item is { } item)
        {
            SpawnAttachedTo(item, Transform(uid).Coordinates);
            _audio.PlayPvs(FaxSound, uid);
            component.LearnedPrints.Add(print.ID);
        }

        if (learned)
            component.NextPrint = _timing.CurTime + component.PrintCooldown;

        _uiUpdates.Add(uid); // #Forge-Change
    }

    private static string GetPrintGroup(FactionResearchPrintPrototype print)
    {
        if (!string.IsNullOrEmpty(print.Group))
            return print.Group;

        var id = print.Item is { } item ? item.Id : print.ID;

        if (id.Contains("Armor", StringComparison.Ordinal))
            return "Armor";

        if (id.Contains("Weapons", StringComparison.Ordinal))
            return "Weapons";

        return id;
    }

    // #Forge-Change-Start
    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (!args.WasModified<FactionResearchPrintPrototype>())
            return;

        CacheStartingTiers();
        var query = EntityQueryEnumerator<FactionResearchComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            if (_ui.IsUiOpen(uid, FactionResearchUiKey.Key))
                _uiUpdates.Add(uid);
        }
    }

    private void CacheStartingTiers()
    {
        _startingTiers.Clear();
        foreach (var print in _proto.EnumeratePrototypes<FactionResearchPrintPrototype>())
        {
            // Random sheets are never learned and cannot unlock another tier.
            if (print.RandomSheet != null)
                continue;

            var key = (print.Faction, GetPrintGroup(print));
            if (!_startingTiers.TryGetValue(key, out var firstTier) || print.Tier < firstTier)
                _startingTiers[key] = print.Tier;
        }
    }
    // #Forge-Change-End

    private bool IsTierUnlocked(FactionResearchComponent component, FactionResearchPrintPrototype print)
    {
        if (print.RandomSheet != null)
            return true;

        if (component.LearnedPrints.Contains(print.ID))
            return true;

        // #Forge-Change-Start
        var group = GetPrintGroup(print);
        if (_startingTiers.TryGetValue((print.Faction, group), out var firstTier) && print.Tier == firstTier)
            return true;
        // #Forge-Change-End

        foreach (var learnedId in component.LearnedPrints)
        {
            if (!_proto.TryIndex(learnedId, out FactionResearchPrintPrototype? learned))
                continue;

            if (learned.Faction != print.Faction || learned.Tier != print.Tier - 1)
                continue;

            if (learned.RandomSheet == null && GetPrintGroup(learned) == group) // #Forge-Change
                return true;
        }

        return false;
    }

    private void OnConvert(EntityUid uid, FactionResearchComponent component, FactionResearchConvertMessage args)
    {
        var faction = GetUserFaction(args.Actor);
        if (faction == null)
            return;

        if (!TryComp<StorageComponent>(uid, out var storage))
            return;

        if (!TryGetEntity(args.Item, out var item) || item == null)
            return;

        if (!storage.Container.Contains(item.Value) || EntityManager.IsQueuedForDeletion(item.Value)) // #Forge-Change
            return;

        var points = GetItemValue(item.Value);
        if (points <= 0)
            return;

        component.Points[faction.Value] = GetPoints(component, faction.Value) + points;
        _popup.PopupEntity(Loc.GetString("faction-research-converted", ("points", points)), uid, args.Actor);
        QueueDel(item.Value);
        _uiUpdates.Add(uid); // #Forge-Change
    }

    // #Forge-Change-Start
    private void OnWithdrawDisk(
        EntityUid uid,
        FactionResearchComponent component,
        FactionResearchWithdrawDiskMessage args)
    {
        var faction = GetUserFaction(args.Actor);
        if (faction == null || args.Amount <= 0)
            return;

        var points = GetPoints(component, faction.Value);
        if (points < args.Amount)
            return;

        component.Points[faction.Value] = points - args.Amount;

        var disk = SpawnAttachedTo("N14FactionResearchDiskBase", Transform(uid).Coordinates);
        var value = EnsureComp<FactionResearchValueComponent>(disk);
        value.PointsOverride = args.Amount;

        _uiUpdates.Add(uid);
    }
    // #Forge-Change-End

    public int GetItemValue(EntityUid item)
    {
        if (TryComp<FactionResearchValueComponent>(item, out var value) && value.PointsOverride is { } over)
            return over;

        var multiplier = 1f;
        if (value?.Category is { } category && _proto.TryIndex(category, out FactionResearchValuePrototype? valueProto))
            multiplier = valueProto.Multiplier;

        var price = 0.0;
        if (TryComp<StaticPriceComponent>(item, out var staticPrice))
            price = staticPrice.Price;

        return (int) MathF.Ceiling((float) price * multiplier);
    }

    // #Forge-Change-Start
    private FactionResearchStateMessage BuildResearchState(
        EntityUid uid,
        FactionResearchComponent component,
        EntityUid user)
    {
        var faction = GetUserFaction(user);

        var state = new FactionResearchStateMessage
        {
            Bench = GetNetEntity(uid),
            Faction = faction?.Id ?? string.Empty,
            Points = faction == null ? 0 : GetPoints(component, faction.Value),
            NextPrint = component.NextPrint,
        };

        if (faction != null)
        {
            foreach (var print in _proto.EnumeratePrototypes<FactionResearchPrintPrototype>())
            {
                if (print.Faction != faction.Value)
                    continue;

                var learned = print.RandomSheet == null && component.LearnedPrints.Contains(print.ID);
                var unlocked = IsTierUnlocked(component, print);
                var name = print.ID;

                if (print.Name is { } locName)
                    name = Loc.GetString(locName);
                else if (print.Item is { } item)
                    name = _proto.Index<EntityPrototype>(item).Name;

                state.Prints.Add(new FactionResearchPrintState
                {
                    Id = print.ID,
                    Name = name,
                    Group = GetPrintGroup(print),
                    Blueprint = print.Item,
                    Random = print.RandomSheet != null,
                    Tier = print.Tier,
                    Cost = print.Cost,
                    Learned = learned,
                    Locked = !learned && !unlocked,
                });
            }
        }

        if (faction != null && TryComp<StorageComponent>(uid, out var storage))
        {
            foreach (var item in storage.Container.ContainedEntities)
            {
                if (EntityManager.IsQueuedForDeletion(item))
                    continue;

                var value = GetItemValue(item);
                if (value <= 0)
                    continue;

                state.Convertibles.Add(new FactionResearchConvertState
                {
                    Item = GetNetEntity(item),
                    Name = MetaData(item).EntityName,
                    Points = value,
                });
            }
        }

        return state;
    }
    // #Forge-Change-End
}
