using System.Linq;
using Robust.Shared.Map;
using static Content.Shared.Interaction.SharedInteractionSystem;

namespace Content.Shared.Construction
{
    public abstract partial class SharedConstructionSystem : EntitySystem
    {
        [Dependency] private SharedMapSystem _mapSystem = default!;

        /// <summary>
        ///     Get predicate for construction obstruction checks.
        /// </summary>
        public Ignored? GetPredicate(bool canBuildInImpassable, MapCoordinates coords)
        {
            if (!canBuildInImpassable)
                return null;

            if (!_mapSystem.TryFindGridAt(coords, out var gridUid, out var grid))
                return null;

            var ignored = _mapSystem.GetAnchoredEntities(gridUid, grid, coords).ToHashSet();
            return e => ignored.Contains(e);
        }
    }
}
