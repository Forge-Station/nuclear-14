using Content.Shared._Forge.Gravity;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;

namespace Content.Shared.Gravity;

public abstract partial class SharedGravitySystem
{
    private bool IsGroundedByMobState(EntityUid uid)
    {
        return TryComp<GroundedOnIncapacitationComponent>(uid, out var grounded) &&
            grounded.LifeStage < ComponentLifeStage.Stopping &&
            TryComp<MobStateComponent>(uid, out var state) && state.CurrentState != MobState.Alive;
    }
}
