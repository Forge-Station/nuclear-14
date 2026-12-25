// Forge-Change: check remembered attackers through the usual utility considerations.
using Content.Server.NPC.Queries;

namespace Content.Server.NPC.Systems;

public sealed partial class NPCUtilitySystem
{
    [Dependency] private NPCRetaliationSystem _retaliation = default!;

    // Keep the current attacker unless a much closer visible hostile needs attention.
    private bool TrySelectRetaliationTarget(NPCBlackboard blackboard, UtilityQueryPrototype query,
        HashSet<EntityUid> candidates, EntityUid? current, EntityUid? latest, out EntityUid target)
    {
        target = default;
        if (current is {} currentTarget && TrySelectAttacker(blackboard, query, candidates, currentTarget, out target))
            return true;

        return latest is {} latestTarget && latest != current &&
               TrySelectAttacker(blackboard, query, candidates, latestTarget, out target);
    }

    private bool TrySelectAttacker(NPCBlackboard blackboard, UtilityQueryPrototype query,
        HashSet<EntityUid> candidates, EntityUid attacker, out EntityUid target)
    {
        const float immediateRange = 3f;
        const float distanceLead = 1.5f;
        target = default;
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);
        if (!candidates.Contains(attacker) || !TryComp(owner, out TransformComponent? xform) ||
            !TryComp(attacker, out TransformComponent? enemy) ||
            !xform.Coordinates.TryDistance(EntityManager, _transform, enemy.Coordinates, out var attackerDistance) ||
            !PassesCombatConsiderations(blackboard, attacker, query, attackerDistance))
            return false;

        target = attacker;
        var bestDistance = Math.Min(immediateRange, attackerDistance - distanceLead);
        if (bestDistance <= 0f || candidates.Count == 1)
            return true;

        foreach (var candidate in candidates)
        {
            if (candidate == attacker || !TryComp(candidate, out TransformComponent? candidateXform) ||
                !xform.Coordinates.TryDistance(EntityManager, _transform, candidateXform.Coordinates, out var distance) ||
                distance >= bestDistance || !PassesCombatConsiderations(blackboard, candidate, query, null) ||
                !_examine.InRangeUnOccluded(owner, candidate, immediateRange, null))
                continue;

            target = candidate;
            bestDistance = distance;
        }
        return true;
    }

    private bool PassesCombatConsiderations(NPCBlackboard blackboard, EntityUid target, UtilityQueryPrototype query,
        float? extendedVisionDistance)
    {
        foreach (var consideration in query.Considerations)
        {
            var score = GetScore(blackboard, target, consideration, extendedVisionDistance);
            if (GetScore(consideration.Curve, score) <= 0f)
                return false;
        }

        return true;
    }
}
