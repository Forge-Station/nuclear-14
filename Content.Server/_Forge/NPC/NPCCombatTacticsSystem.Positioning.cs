using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Server.NPC.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server._Forge.NPC;

public sealed partial class NPCCombatTacticsSystem
{
    private const int MaxNearbyShooters = 16;

    private uint _tacticsSearchTick;
    private int _tacticsSearchCount;

    // Bound bursts when many NPCs acquire a target together. Basic firing-distance control never waits.
    private bool TrySpendTacticsSearch()
    {
        if (_tacticsSearchTick != _timing.CurTick.Value)
        {
            _tacticsSearchTick = _timing.CurTick.Value;
            _tacticsSearchCount = 0;
        }
        if (_tacticsSearchCount >= 8) return false;
        _tacticsSearchCount++;
        return true;
    }

    private void RefreshNearbyShooters(EntityUid uid, NPCCombatTacticsComponent tactics, MapCoordinates origin)
    {
        if (_timing.CurTime < tactics.NextAllyScan || !TrySpendTacticsSearch()) return;
        tactics.NextAllyScan = _timing.CurTime + TimeSpan.FromSeconds(1);
        tactics.NearbyShooters.Clear();
        _neighbors.Clear();
        _lookup.GetEntitiesInRange(origin, 10f, _neighbors);
        foreach (var (other, _) in _neighbors)
        {
            if (other == uid || !IsPositioningAlly(uid, other) ||
                !CanObserve(uid, other, 10f)) continue;
            tactics.NearbyShooters.Add(other);
            if (tactics.NearbyShooters.Count >= MaxNearbyShooters) break;
        }
        tactics.KnownEnemyCount = 1; // The acquired target is already known, even beyond the local scan radius.
        if (tactics.Style != NPCCombatStyle.Humanoid || tactics.NearbyShooters.Count < 2) return;
        _factions.GetNearbyHostiles(uid, 10f, _threats);
        foreach (var threat in _threats)
        {
            if (threat == tactics.Target || _containers.IsEntityInContainer(threat) ||
                !TryComp<MobStateComponent>(threat, out var state) || state.CurrentState != MobState.Alive ||
                !CanObserve(uid, threat, 10f)) continue;
            if (++tactics.KnownEnemyCount > MaxNearbyShooters) break;
        }
    }

    private bool IsPositioningAlly(EntityUid uid, EntityUid other)
    {
        return HasComp<NPCRangedCombatComponent>(other) && IsActiveCombatAlly(uid, other);
    }

    private bool TryGetPositioningAlly(EntityUid uid, EntityUid other, MapId map,
        [NotNullWhen(true)] out NPCCombatTacticsComponent? tactics, [NotNullWhen(true)] out NPCRangedCombatComponent? combat)
    {
        tactics = null;
        return TryComp(other, out combat) && IsActiveCombatAlly(uid, other) && TryComp(other, out tactics) &&
               TryComp(other, out TransformComponent? xform) && xform.MapID == map;
    }

    private bool IsActiveCombatAlly(EntityUid uid, EntityUid other)
    {
        return IsActiveNpc(other) &&
               TryComp<MobStateComponent>(other, out var state) && state.CurrentState == MobState.Alive &&
               _factions.IsEntityFriendly(uid, other);
    }

    private void PreferFreeMeleeApproach(EntityUid uid, NPCCombatTacticsComponent tactics, EntityUid target,
        MapCoordinates origin, Vector2 toward, Vector2 side)
    {
        if (_timing.CurTime < tactics.NextAllyScan || !TrySpendTacticsSearch()) return;
        // A sprinting pack can reach bite range within one second.
        tactics.NextAllyScan = _timing.CurTime + TimeSpan.FromSeconds(0.4);

        var center = origin.Position + toward;
        var left = center + side * 0.75f;
        var right = center - side * 0.75f;
        var leftCost = 0f;
        var rightCost = 0f;
        var count = 0;
        _neighbors.Clear();
        _lookup.GetEntitiesInRange(origin, 3f, _neighbors);
        foreach (var (other, _) in _neighbors)
        {
            if (other == uid || !TryComp<NPCMeleeCombatComponent>(other, out var melee) ||
                melee.Target != target || !IsActiveCombatAlly(uid, other)) continue;

            var position = _transform.GetWorldPosition(other);
            leftCost += Math.Max(0f, 2.25f - Vector2.DistanceSquared(left, position));
            rightCost += Math.Max(0f, 2.25f - Vector2.DistanceSquared(right, position));
            if (++count >= 8) break;
        }

        if (Math.Abs(leftCost - rightCost) > 0.25f)
            tactics.MovingLeft = leftCost < rightCost;
    }

    private Vector2 AllyPosition(EntityUid other, NPCCombatTacticsComponent tactics, MapId map)
    {
        var reserved = tactics.CoverPosition ?? (tactics.PositionUntil > _timing.CurTime ? tactics.FirePosition : null);
        if (reserved is {} point)
        {
            var coordinates = _transform.ToMapCoordinates(point);
            if (coordinates.MapId == map)
                return coordinates.Position;
        }
        return _transform.GetWorldPosition(other);
    }

    // A soft preference, not an assigned enemy or a compulsory sector around the target.
    private float AllyPositionCost(EntityUid uid, NPCCombatTacticsComponent tactics, MapCoordinates point)
    {
        var cost = 0f;
        foreach (var other in tactics.NearbyShooters)
        {
            if (!TryGetPositioningAlly(uid, other, point.MapId, out var ally, out var combat)) continue;
            var position = AllyPosition(other, ally, point.MapId);
            cost += Math.Max(0f, 1.75f - Vector2.Distance(point.Position, position)) * 3f;
            if (_containers.IsEntityInContainer(combat.Target) ||
                !TryComp(combat.Target, out TransformComponent? enemy) || enemy.MapID != point.MapId)
                continue;
            var shot = _transform.GetWorldPosition(enemy) - position;
            if (shot.LengthSquared() < 0.01f) continue;
            var along = Vector2.Dot(point.Position - position, shot) / shot.LengthSquared();
            if (along > 0.05f && along < 0.95f)
                cost += Math.Max(0f, 0.75f - Vector2.Distance(point.Position, position + shot * along)) * 4f;
        }
        return cost;
    }

    private static void ClearFirePosition(NPCCombatTacticsComponent tactics)
    {
        tactics.FirePosition = null;
        tactics.PositionUntil = TimeSpan.Zero;
        tactics.IsFlanking = false;
    }

    private bool TryFirePosition(NPCCombatTacticsComponent tactics, in FiringPositionContext firing, out Vector2 direction)
    {
        direction = default;
        var origin = firing.Origin;
        var enemy = firing.TargetPosition;
        if (tactics.TargetStillSince == TimeSpan.Zero || Vector2.DistanceSquared(enemy, tactics.StillTargetPosition) > 0.5625f)
        {
            tactics.TargetStillSince = _timing.CurTime;
            tactics.StillTargetPosition = enemy;
        }
        // Closing/retreating and obstacle traversal take precedence over group spacing.
        var distance = Vector2.Distance(origin.Position, enemy);
        if (!firing.IsInRange(distance))
        {
            ClearFirePosition(tactics);
            return false;
        }
        if (tactics.FirePosition is {} chosen && tactics.PositionUntil > _timing.CurTime)
        {
            var point = _transform.ToMapCoordinates(chosen);
            if ((!tactics.IsFlanking || CanFlank(firing.Shooter, tactics, firing.Target, origin)) &&
                ValidFirePosition(firing, point) &&
                (!tactics.IsFlanking || SafeFlankSegment(tactics, firing, point)))
            {
                direction = point.Position - origin.Position;
                if (direction.LengthSquared() > 0.16f)
                {
                    direction = direction.Normalized();
                    tactics.Decision = tactics.IsFlanking ? "SeekFlank" : "SeekFirePosition";
                    return true;
                }
                // Strafing away from the new anchor must not send us back to the same point.
                tactics.Anchor = chosen;
                ClearFirePosition(tactics);
                return false;
            }
        }
        ClearFirePosition(tactics);
        if (_timing.CurTime < tactics.NextPositionSearch || tactics.NearbyShooters.Count == 0 || !TrySpendTacticsSearch()) return false;
        tactics.NextPositionSearch = _timing.CurTime + TimeSpan.FromSeconds(1.2);
        if (tactics.Style == NPCCombatStyle.Humanoid &&
            TrySelectFlank(tactics, firing, out direction))
            return true;
        var current = AllyPositionCost(firing.Shooter, tactics, origin);
        if (current < 1f) return false;
        var best = current - 0.75f; // A meaningful improvement is required before abandoning the present position.
        var side = new Vector2(-(enemy - origin.Position).Y, (enemy - origin.Position).X).Normalized();
        for (var i = 0; i < 6; i++)
        {
            var offset = side * ((i % 2 == 0 ? 1f : -1f) * (1.5f + i / 2));
            var point = new MapCoordinates(origin.Position + offset, origin.MapId);
            var score = AllyPositionCost(firing.Shooter, tactics, point) + offset.Length() * 0.25f;
            if (score >= best || !ValidFirePosition(firing, point)) continue;
            best = score;
            tactics.FirePosition = _transform.ToCoordinates(firing.Grid.Owner, point);
        }
        if (tactics.FirePosition is not {} selected) return false;
        tactics.PositionUntil = _timing.CurTime + TimeSpan.FromSeconds(3);
        direction = (_transform.ToWorldPosition(selected) - origin.Position).Normalized();
        tactics.Decision = "SeekFirePosition";
        return true;
    }

    private bool ValidFirePosition(in FiringPositionContext firing, MapCoordinates point)
    {
        return point.MapId == firing.Origin.MapId &&
               firing.IsInRange(Vector2.Distance(point.Position, firing.TargetPosition)) &&
               Vector2.DistanceSquared(point.Position, firing.Origin.Position) <= 16f &&
               CanFireAndReach(firing, point);
    }

    private bool CanFireAndReach(in FiringPositionContext firing, MapCoordinates point, float? visibilityRange = null)
    {
        if (!_weather.CanSeeThroughWeather(_transform.ToCoordinates(firing.Grid.Owner, point), firing.Target) ||
            !HasFiringLineFrom(firing.Shooter, firing.Target, point))
            return false;

        // A newly selected cover spot also needs an unobstructed view of the target.
        if (visibilityRange is {} range)
        {
            var uid = firing.Shooter;
            var target = firing.Target;
            var enemy = new MapCoordinates(firing.TargetPosition, firing.Origin.MapId);
            if (!_interaction.InRangeUnobstructed(point, enemy, range, predicate: e => e == uid || e == target))
                return false;
        }

        return CanWalk(firing.Shooter, firing.Target, firing.Origin, point.Position, firing.Grid, firing.BodyRadius);
    }

    private readonly record struct FiringPositionContext(EntityUid Shooter, EntityUid Target,
        MapCoordinates Origin, Vector2 TargetPosition, Entity<MapGridComponent> Grid, float BodyRadius,
        float MinimumRange, float MaximumRange)
    {
        public bool IsInRange(float distance) => distance >= MinimumRange && distance <= MaximumRange;
    }
}
