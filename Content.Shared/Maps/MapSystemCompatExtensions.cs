using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Shared.Maps;

/// <summary>
/// Helpers kept from the removed IMapManager API (engine v280) that returned grid collections directly.
/// </summary>
public static class MapSystemCompatExtensions
{
    public static List<Entity<MapGridComponent>> FindGridsIntersecting(
        this SharedMapSystem mapSystem,
        MapId mapId,
        Box2 worldAABB,
        bool approx = SharedMapSystem.Approximate,
        bool includeMap = SharedMapSystem.IncludeMap)
    {
        var grids = new List<Entity<MapGridComponent>>();
        mapSystem.FindGridsIntersecting(mapId, worldAABB, ref grids, approx, includeMap);
        return grids;
    }

    public static List<Entity<MapGridComponent>> FindGridsIntersecting(
        this SharedMapSystem mapSystem,
        MapId mapId,
        Box2Rotated worldBounds,
        bool approx = SharedMapSystem.Approximate,
        bool includeMap = SharedMapSystem.IncludeMap)
    {
        var grids = new List<Entity<MapGridComponent>>();
        mapSystem.FindGridsIntersecting(mapId, worldBounds, ref grids, approx, includeMap);
        return grids;
    }
}
