using System.Linq;
using System.Numerics;
using Content.Shared.Damage.Components;
using Content.Shared.Weapons.Ranged;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Reflect;
using Robust.Shared.Map;
using Robust.Shared.Physics;

namespace Content.Server.Weapons.Ranged.Systems;

public sealed partial class GunSystem
{
    private (EntityUid? Hit, bool Lethal) TraceExecutionHitscan(HitscanPrototype hitscan, EntityCoordinates origin,
        Vector2 direction, EntityUid gun, EntityUid? user, EntityUid target, bool contactShot)
    {
        var source = user ?? gun;
        for (var segment = 0; segment < 3; segment++)
        {
            var from = origin.ToMap(EntityManager, _transform);
            var hit = GetExecutionHitscanHit(from, direction, hitscan, source, target, segment == 0 && contactShot);
            if (hit == null)
            {
                FireEffects(origin, hitscan.MaxLength, direction.ToAngle(), hitscan);
                break;
            }

            var entity = hit.Value.HitEntity;
            FireEffects(origin, hit.Value.Distance, direction.ToAngle(), hitscan, entity);

            var reflect = new HitScanReflectAttemptEvent(user, gun, hitscan.Reflective, direction, false);
            if (hitscan.Reflective != ReflectType.None)
                RaiseLocalEvent(entity, ref reflect);

            if (!reflect.Reflected)
                return (entity, segment == 0 && entity == target && !hitscan.NonLethalOnExecution);

            source = entity;
            origin = Transform(entity).Coordinates;
            direction = reflect.Direction;
        }

        return (null, false);
    }

    private RayCastResults? GetExecutionHitscanHit(MapCoordinates from, Vector2 direction, HitscanPrototype hitscan,
        EntityUid source, EntityUid target, bool contactShot)
    {
        // A contact shot has no aim vector, and a normal ray excludes its shooter.
        List<RayCastResults> hits = contactShot
            ? [new RayCastResults(0f, from.Position, target)]
            : Physics.IntersectRay(from.MapId, new CollisionRay(from.Position, direction, hitscan.CollisionMask),
                hitscan.MaxLength, source, false).ToList();

        if (hits.Count == 0)
            return null;

        var ev = new HitScanAfterRayCastEvent(hits);
        RaiseLocalEvent(source, ref ev);
        if (ev.RayCastResults is not { Count: > 0 } results)
            return null;

        if (_container.IsEntityOrParentInContainer(source))
            return results[0];

        foreach (var hit in results)
        {
            if (hit.HitEntity == target || CompOrNull<RequireProjectileTargetComponent>(hit.HitEntity)?.Active != true)
                return hit;
        }

        return null;
    }
}
