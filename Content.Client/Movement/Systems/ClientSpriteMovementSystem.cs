using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
// #Forge-Change-Start
using Content.Client.DamageState;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
// #Forge-Change-End
using Robust.Client.GameObjects;
using Robust.Shared.Timing;

namespace Content.Client.Movement.Systems;

/// <summary>
/// Controls the switching of motion and standing still animation
/// </summary>
public sealed class ClientSpriteMovementSystem : SharedSpriteMovementSystem
{
    [Dependency] private readonly IGameTiming _timing = default!;

    private EntityQuery<SpriteComponent> _spriteQuery;

    public override void Initialize()
    {
        base.Initialize();

        _spriteQuery = GetEntityQuery<SpriteComponent>();

        SubscribeLocalEvent<SpriteMovementComponent, AfterAutoHandleStateEvent>(OnAfterAutoHandleState);
    }

    private void OnAfterAutoHandleState(Entity<SpriteMovementComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (!_spriteQuery.TryGetComponent(ent, out var sprite))
            return;

        // #Forge-Change-Start: dragging a corpse must preserve its damage-state sprite.
        if (HasComp<DamageStateVisualsComponent>(ent) && TryComp<MobStateComponent>(ent, out var mobState) &&
            mobState.CurrentState != MobState.Alive)
            return;
        // #Forge-Change-End

        if (ent.Comp.IsMoving)
        {
            foreach (var (layer, state) in ent.Comp.MovementLayers)
            {
                sprite.LayerSetData(layer, state);
            }
        }
        else
        {
            foreach (var (layer, state) in ent.Comp.NoMovementLayers)
            {
                sprite.LayerSetData(layer, state);
            }
        }
    }
}
