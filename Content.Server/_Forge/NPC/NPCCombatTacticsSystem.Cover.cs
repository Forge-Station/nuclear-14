using System.Numerics;
using Content.Shared._Forge.Structures.BallisticCover;
using Content.Shared.Physics;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.NPC.Systems;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;

namespace Content.Server._Forge.NPC;

public sealed partial class NPCCombatTacticsSystem
{
    private readonly HashSet<Entity<BallisticCoverComponent>> _covers = new();
    private readonly HashSet<EntityUid> _threats = new();
    private readonly HashSet<Entity<NPCCombatTacticsComponent>> _neighbors = new();
    [Dependency] private NpcFactionSystem _factions = default!;

    private bool TryCover(NPCCombatTacticsComponent tactics, in FiringPositionContext firing, out Vector2 direction)
    {
        direction = default;
        var uid = firing.Shooter;
        var origin = firing.Origin;
        var position = origin.Position;
        var enemy = firing.TargetPosition;
        var range = Vector2.Distance(position, enemy);
        if (_timing.CurTime >= tactics.NextThreatScan && TrySpendTacticsSearch())
        {
            tactics.NextThreatScan = _timing.CurTime + TimeSpan.FromSeconds(0.8);
            tactics.VisibleShooters.Clear();
            _factions.GetNearbyHostiles(uid, 10f, _threats);
            foreach (var threat in _threats)
            {
                if (threat == firing.Target || !_guns.TryGetGun(threat, out _, out _) ||
                    !TryComp<MobStateComponent>(threat, out var state) || state.CurrentState != MobState.Alive ||
                    !_weather.CanSeeThroughWeather(uid, threat) ||
                    !_interaction.InRangeUnobstructed(uid, threat, 10.1f)) continue;
                tactics.VisibleShooters.Add(threat);
                if (tactics.VisibleShooters.Count >= 4) break;
            }
        }
        if (range >= firing.MinimumRange - 0.5f && range <= firing.MaximumRange + 0.5f &&
            ProtectedByCover(uid, origin, enemy, out var current) &&
            HasFiringLineFrom(uid, firing.Target, origin, ignoreMobs: true) &&
            SafeFromOtherShooters(uid, tactics, origin, firing.Grid.Owner))
        {
            tactics.Cover = current;
            tactics.CoverPosition = null;
            tactics.Decision = "HoldCover";
            return true;
        }

        if (tactics.CoverPosition is {} selected && tactics.Cover is {} selectedCover && Exists(selectedCover))
        {
            var spot = _transform.ToMapCoordinates(selected);
            if (spot.MapId == origin.MapId && firing.IsInRange(Vector2.Distance(spot.Position, enemy)) &&
                CanUseCoverPosition(tactics, firing, spot, selectedCover))
            {
                direction = spot.Position - position;
                direction = direction.LengthSquared() < 0.01f ? Vector2.Zero : direction.Normalized();
                tactics.Decision = "SeekCover";
                return true;
            }
        }
        tactics.Cover = null;
        tactics.CoverPosition = null;
        if (_timing.CurTime < tactics.NextCoverSearch || !TrySpendTacticsSearch()) return false;
        tactics.NextCoverSearch = _timing.CurTime + TimeSpan.FromSeconds(0.8);

        _covers.Clear();
        _lookup.GetEntitiesInRange(origin, tactics.CoverSearchRange, _covers);
        var best = float.MaxValue;
        var count = 0;
        foreach (var (coverUid, cover) in _covers)
        {
            if (!TryComp<FixturesComponent>(coverUid, out var fixtures) ||
                !fixtures.Fixtures.TryGetValue(cover.Fixture, out var fixture)) continue;
            if (++count > 8) break;
            var pose = new Robust.Shared.Physics.Transform(_transform.GetWorldPosition(coverUid), _transform.GetWorldRotation(coverUid));
            var bounds = fixture.Shape.ComputeAABB(pose, 0);
            var away = bounds.Center - enemy;
            if (away.LengthSquared() < 0.01f) continue;
            away = away.Normalized();
            var extent = (Math.Abs(away.X) * bounds.Width + Math.Abs(away.Y) * bounds.Height) * 0.5f;
            var point = bounds.Center + away * (extent + firing.BodyRadius + 0.2f);
            var distance = Vector2.Distance(point, enemy);
            var travel = Vector2.Distance(position, point);
            if (!firing.IsInRange(distance) || travel > tactics.CoverSearchRange)
                continue;
            var spot = new MapCoordinates(point, origin.MapId);
            var score = travel + cover.PenetrationChance * 3f + AllyPositionCost(uid, tactics, spot);
            if (score >= best || !CanUseCoverPosition(tactics, firing, spot, coverUid, visibilityRange: distance + 0.1f))
                continue;
            best = score;
            tactics.Cover = coverUid;
            tactics.CoverPosition = _transform.ToCoordinates(firing.Grid.Owner, spot);
        }
        if (tactics.CoverPosition == null) return false;
        direction = (_transform.ToWorldPosition(tactics.CoverPosition.Value) - position).Normalized();
        tactics.Decision = "SeekCover";
        return true;
    }

    private bool CanUseCoverPosition(NPCCombatTacticsComponent tactics, in FiringPositionContext firing,
        MapCoordinates spot, EntityUid cover, float? visibilityRange = null)
    {
        return ProtectedByCover(firing.Shooter, spot, firing.TargetPosition, out var blocker) && blocker == cover &&
               SafeFromOtherShooters(firing.Shooter, tactics, spot, firing.Grid.Owner) && !Reserved(firing.Shooter, spot) &&
               CanFireAndReach(firing, spot, visibilityRange);
    }

    private bool Reserved(EntityUid uid, MapCoordinates spot)
    {
        _neighbors.Clear();
        _lookup.GetEntitiesInRange(spot, 0.8f, _neighbors);
        foreach (var (other, tactics) in _neighbors)
            if (other != uid && IsPositioningAlly(uid, other) && tactics.Decision == "HoldCover") return true;
        // An approaching NPC can reserve a point before physically arriving there.
        _neighbors.Clear();
        _lookup.GetEntitiesInRange(spot, 5f, _neighbors);
        foreach (var (other, tactics) in _neighbors)
        {
            if (other == uid || !IsPositioningAlly(uid, other) ||
                !(tactics.Decision == "SeekCover" && tactics.CoverPosition is {} || tactics.PositionUntil > _timing.CurTime) ||
                (tactics.CoverPosition ?? tactics.FirePosition) is not {} point)
                continue;

            var reserved = _transform.ToMapCoordinates(point);
            if (reserved.MapId == spot.MapId && Vector2.DistanceSquared(reserved.Position, spot.Position) < 0.64f)
                return true;
        }
        return false;
    }

    private bool SafeFromOtherShooters(EntityUid uid, NPCCombatTacticsComponent tactics, MapCoordinates position, EntityUid grid)
    {
        if (tactics.VisibleShooters.Count == 0) return true;
        var coordinates = _transform.ToCoordinates(grid, position);
        foreach (var other in tactics.VisibleShooters)
        {
            if (!TryComp(other, out TransformComponent? xform) || xform.MapID != position.MapId ||
                !TryComp<MobStateComponent>(other, out var state) || state.CurrentState != MobState.Alive ||
                !_weather.CanSeeThroughWeather(coordinates, other)) continue;
            var point = _transform.GetWorldPosition(xform);
            if (!_interaction.InRangeUnobstructed(position, other, Vector2.Distance(point, position.Position) + 0.1f,
                    predicate: e => e == uid)) continue;
            if (!ProtectedByCover(uid, position, point, out _)) return false;
        }
        return true;
    }

    private bool ProtectedByCover(EntityUid uid, MapCoordinates position, Vector2 enemy, out EntityUid coverUid)
    {
        coverUid = default;
        var delta = position.Position - enemy;
        var length = delta.Length();
        if (length < 0.01f) return false;
        var ray = new CollisionRay(enemy, delta / length, (int) CollisionGroup.LowCoverImpassable);
        foreach (var hit in _physics.IntersectRay(position.MapId, ray, length, uid, returnOnFirstHit: false))
        {
            if (!TryComp<BallisticCoverComponent>(hit.HitEntity, out var cover) ||
                !TryComp<PhysicsComponent>(hit.HitEntity, out var body) || !body.CanCollide ||
                hit.Distance <= cover.PassRange || length - hit.Distance > cover.PassRange) continue;
            coverUid = hit.HitEntity;
            return true;
        }
        return false;
    }
}
