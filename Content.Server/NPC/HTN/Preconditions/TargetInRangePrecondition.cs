using Robust.Shared.Map;

namespace Content.Server.NPC.HTN.Preconditions;

/// <summary>
/// Is the specified key within the specified range of us.
/// </summary>
public sealed partial class TargetInRangePrecondition : HTNPrecondition
{
    [Dependency] private IEntityManager _entManager = default!;

    [DataField("targetKey", required: true)] public string TargetKey = default!;

    [DataField("rangeKey", required: true)]
    public string RangeKey = default!;

    public override bool IsMet(NPCBlackboard blackboard)
    {
        if (!blackboard.TryGetValue<EntityCoordinates>(NPCBlackboard.OwnerCoordinates, out var coordinates, _entManager))
            return false;

        if (!blackboard.TryGetValue<EntityUid>(TargetKey, out var target, _entManager) ||
            !_entManager.TryGetComponent<TransformComponent>(target, out var targetXform))
            return false;

        // #Forge-Change-Start: Melee attacks must include the arrival distance used by MoveToOperator.
        var range = blackboard.GetValueOrDefault<float>(RangeKey, _entManager);
        if (RangeKey == "MeleeRange" && targetXform.MapID != MapId.Nullspace)
            return coordinates.TryDistance(_entManager, targetXform.Coordinates, out var distance) && distance <= range;

        return _entManager.System<SharedTransformSystem>().InRange(coordinates, targetXform.Coordinates, range);
        // #Forge-Change-End
    }
}
