using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;

namespace Content.Shared.Gravity;

public abstract partial class SharedFloatingVisualizerSystem
{
    [Dependency] private readonly MobStateSystem _mobState = default!;

    private void InitializeLevitation()
    {
        SubscribeLocalEvent<FloatingVisualsComponent, MobStateChangedEvent>(OnMobStateChanged);
    }

    private bool IsFloatingSuppressed(EntityUid uid, FloatingVisualsComponent component)
    {
        return component.DisableOnDead && _mobState.IsDead(uid);
    }

    private void OnMobStateChanged(Entity<FloatingVisualsComponent> ent, ref MobStateChangedEvent args)
    {
        RefreshFloating(ent, ent.Comp);
    }
}
