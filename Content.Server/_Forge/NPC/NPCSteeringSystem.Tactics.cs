// Forge-Change: interpret tactical movement before normal steering.
using System.Numerics;
using Content.Server._Forge.NPC;
using Content.Server.NPC.Components;
using Content.Shared.Movement.Components;

namespace Content.Server.NPC.Systems;

public sealed partial class NPCSteeringSystem
{
    [Dependency] private NPCCombatTacticsSystem _combatTactics = default!;
    [Dependency] private NPCEncounterReturnSystem _encounterReturn = default!;

    // Null leaves movement to pursuit. A zero direction clears input and holds position.
    private Vector2? GetForgeCombatDirection(EntityUid uid, InputMoverComponent mover, NPCSteeringComponent steering,
        TransformComponent xform, float moveSpeed, out bool returning)
    {
        // Register may reuse the same steering component for a new combat target.
        returning = steering.Coordinates.EntityId == xform.GridUid &&
                    TryComp<NPCEncounterReturnComponent>(uid, out var encounter) &&
                    encounter.ReturnSteering == steering && steering.Coordinates.Equals(encounter.Home);

        // Hold at home until the next return check instead of blending in the previous movement.
        var atHome = returning && steering.Status == SteeringStatus.InRange;
        var direction = Vector2.Zero;
        if (!atHome && !_combatTactics.TryGetMovement(uid, steering, xform, moveSpeed, out direction))
            return null;

        ResetStuck(steering, xform.Coordinates);
        if (direction == Vector2.Zero)
        {
            Array.Clear(steering.Interest);
            Array.Clear(steering.Danger);
            steering.LastSteerDirection = Vector2.Zero;
            SetDirection(uid, mover, steering, Vector2.Zero, false);
        }
        return direction;
    }
}
