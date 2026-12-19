using Content.Server.NPC.Components;
using Content.Server.NPC.HTN;
using Content.Server.NPC.HTN.PrimitiveTasks;
using Content.Server.Storage.Components;
using Content.Server.Storage.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Storage.Components;

namespace Content.Server._Forge.NPC;

public sealed partial class NPCCombatTacticsSystem
{
    private const float StorageObservationRange = 45f;

    [Dependency] private HTNSystem _htn = default!;
    [Dependency] private EntityStorageSystem _storage = default!;
    private readonly HashSet<Entity<NPCCombatTacticsComponent>> _observers = new();

    private void InitializeStorageObservation()
    {
        // Contents have not yet been inserted/hidden at this point; test actual observation here.
        SubscribeLocalEvent<EntityStorageComponent, StorageBeforeCloseEvent>(OnStorageClosing);
        SubscribeLocalEvent<NPCObservedStorageComponent, StorageAfterCloseEvent>(OnStorageClosed);
    }

    private void OnStorageClosing(Entity<EntityStorageComponent> storage, ref StorageBeforeCloseEvent args)
    {
        if (!_enabled || args.Contents.Count == 0)
            return;

        _observers.Clear();
        _lookup.GetEntitiesInRange(_transform.GetMapCoordinates(storage), StorageObservationRange, _observers);
        foreach (var (uid, tactics) in _observers)
        {
            if (tactics.Style != NPCCombatStyle.Humanoid || !IsActiveNpc(uid) ||
                !TryComp<NPCBarrierComponent>(uid, out var policy) || !policy.OpenBarriers)
                continue;

            EntityUid enemy;
            if (TryComp<NPCRangedCombatComponent>(uid, out var ranged))
                enemy = ranged.Target;
            else if (TryComp<NPCMeleeCombatComponent>(uid, out var melee))
                enemy = melee.Target;
            else if (!TryGetPursuitTarget(uid, out enemy, out _))
                continue;

            if (!args.Contents.Contains(enemy) ||
                !TryComp<MobStateComponent>(enemy, out var state) || state.CurrentState != MobState.Alive ||
                !CanObserve(uid, enemy, StorageObservationRange))
                continue;

            EnsureComp<NPCObservedStorageComponent>(storage.Owner).Witnesses.Add((uid, enemy));
        }
    }

    private void OnStorageClosed(Entity<NPCObservedStorageComponent> ent, ref StorageAfterCloseEvent args)
    {
        RemCompDeferred<NPCObservedStorageComponent>(ent.Owner);
        if (!TryComp<EntityStorageComponent>(ent.Owner, out var storage))
            return;

        // The close can fail to insert a target. Only confirmed entries should interrupt the current plan.
        foreach (var (uid, target) in ent.Comp.Witnesses)
        {
            if (!storage.Contents.Contains(target) || !TryComp<NPCCombatTacticsComponent>(uid, out var tactics) ||
                tactics.StorageMemorySeconds <= 0f || !TryComp<HTNComponent>(uid, out var htn))
                continue;

            tactics.ObservedStorage = ent.Owner;
            tactics.HiddenTarget = target;
            tactics.InspectUntil = _timing.CurTime + TimeSpan.FromSeconds(tactics.StorageMemorySeconds);
            _htn.Replan(htn);
        }
        ent.Comp.Witnesses.Clear();
    }

    public bool TryGetObservedStorage(EntityUid uid, out EntityUid storage, out EntityUid hiddenTarget)
    {
        storage = default;
        hiddenTarget = default;
        if (!_enabled || !IsActiveNpc(uid) ||
            !TryComp<NPCCombatTacticsComponent>(uid, out var tactics) || tactics.InspectUntil <= _timing.CurTime ||
            tactics.ObservedStorage is not {} observed ||
            !TryComp<EntityStorageComponent>(observed, out var component) || component.Open ||
            !TryComp(uid, out TransformComponent? xform) || !TryComp(observed, out TransformComponent? box) ||
            xform.MapID != box.MapID) return false;
        if (TryComp<MobStateComponent>(tactics.HiddenTarget, out var state) && state.CurrentState == MobState.Alive &&
            !_containers.IsEntityInContainer(tactics.HiddenTarget) &&
            CanObserve(uid, tactics.HiddenTarget, StorageObservationRange))
        {
            // A visible escape is new evidence. An unseen escape still leaves the known crate to inspect.
            var distance = (_transform.GetWorldPosition(xform) - _transform.GetWorldPosition(tactics.HiddenTarget)).Length();
            ObserveTarget(uid, tactics, tactics.HiddenTarget, distance);
            ForgetObservedStorage(uid);
            return false;
        }
        storage = observed;
        hiddenTarget = tactics.HiddenTarget;
        return true;
    }

    internal HTNOperatorStatus InspectObservedStorage(EntityUid uid, EntityUid storage)
    {
        if (!_interaction.InRangeUnobstructed(uid, storage, SharedInteractionSystem.InteractionRange - 0.1f))
            return HTNOperatorStatus.Continuing;
        // Normal access, welding, locks and opening events apply; knowledge is not permission to bypass them.
        return _storage.TryOpenStorage(uid, storage, silent: true) ? HTNOperatorStatus.Finished : HTNOperatorStatus.Failed;
    }

    public void ForgetObservedStorage(EntityUid uid)
    {
        if (!TryComp<NPCCombatTacticsComponent>(uid, out var tactics)) return;
        tactics.ObservedStorage = null;
        tactics.InspectUntil = TimeSpan.Zero;
        tactics.HiddenTarget = default;
    }
}
