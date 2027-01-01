using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.NPC;
using Content.Server.NPC.Components;
using Content.Server.NPC.HTN;
using Content.Server.NPC.HTN.PrimitiveTasks;
using Content.Server.NPC.Systems;
using Content.Shared.Interaction;
using Robust.Shared.Map;

namespace Content.Server._Forge.NPC;

/// <summary>Investigate only a storage entity whose entry was witnessed; use normal navigation and access.</summary>
public sealed partial class NPCInspectStorageOperator : HTNOperator, IHtnConditionalShutdown
{
    [Dependency] private IEntityManager _entities = default!;
    public HTNPlanState ShutdownState { get; } = HTNPlanState.TaskFinished;

    public override Task<(bool Valid, Dictionary<string, object>? Effects)> Plan(NPCBlackboard blackboard, CancellationToken cancelToken)
    {
        var uid = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);
        var valid = _entities.System<NPCCombatTacticsSystem>().TryGetObservedStorage(uid, out _, out var hidden);
        Dictionary<string, object>? effects = valid ? new() { ["Target"] = hidden } : null;
        return Task.FromResult((valid, effects));
    }

    public override HTNOperatorStatus Update(NPCBlackboard blackboard, float frameTime)
    {
        var uid = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);
        var tactics = _entities.System<NPCCombatTacticsSystem>();
        if (!tactics.TryGetObservedStorage(uid, out var box, out var hidden))
            return HTNOperatorStatus.Finished;

        // HTN may keep the same inspection task after a second witnessed entry.
        // Follow the box itself so normal steering can also track a moved container.
        if (!_entities.TryGetComponent<NPCSteeringComponent>(uid, out var steering) ||
            steering.Coordinates.EntityId != box)
        {
            blackboard.SetValue("Target", hidden);
            var destination = new EntityCoordinates(box, Vector2.Zero);
            steering = _entities.System<NPCSteeringSystem>().Register(uid, destination, steering);
            steering.Range = SharedInteractionSystem.InteractionRange - 0.1f;
            steering.ArriveOnLineOfSight = false;
            steering.ForceMove = true;
            steering.Status = SteeringStatus.Moving;
            steering.FailedPathCount = 0;
        }

        if (steering.Status == SteeringStatus.NoPath)
            return HTNOperatorStatus.Failed;

        return tactics.InspectObservedStorage(uid, box);
    }

    public void ConditionalShutdown(NPCBlackboard blackboard)
    {
        var uid = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);
        _entities.System<NPCCombatTacticsSystem>().ForgetObservedStorage(uid);
        _entities.System<NPCSteeringSystem>().Unregister(uid);
        blackboard.Remove<EntityUid>("Target");
    }
}
