using Content.Shared._Forge.Gravity;
using Content.Shared.Gravity;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;

namespace Content.Server._Forge.Gravity;

public sealed class GroundedOnIncapacitationSystem : EntitySystem
{
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;
    [Dependency] private readonly SharedFloatingVisualizerSystem _floating = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<GroundedOnIncapacitationComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<GroundedOnIncapacitationComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<GroundedOnIncapacitationComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnStartup(Entity<GroundedOnIncapacitationComponent> ent, ref ComponentStartup args)
    {
        Refresh(ent);
        _floating.RefreshFloating(ent);
    }

    private void OnMobStateChanged(Entity<GroundedOnIncapacitationComponent> ent, ref MobStateChangedEvent args)
    {
        Refresh(ent);
    }

    private void Refresh(Entity<GroundedOnIncapacitationComponent> ent)
    {
        if (!TryComp<PhysicsComponent>(ent, out var body))
            return;

        if (_mobState.IsIncapacitated(ent))
        {
            ent.Comp.OriginalBodyStatus ??= body.BodyStatus;
            _physics.SetBodyStatus(ent, body, BodyStatus.OnGround);
        }
        else
            Restore(ent, body);
    }

    private void OnShutdown(Entity<GroundedOnIncapacitationComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        if (TryComp<PhysicsComponent>(ent, out var body))
            Restore(ent, body);
        _floating.RefreshFloating(ent);
    }

    private void Restore(Entity<GroundedOnIncapacitationComponent> ent, PhysicsComponent body)
    {
        if (ent.Comp.OriginalBodyStatus is not { } original)
            return;

        _physics.SetBodyStatus(ent, body, original);
        ent.Comp.OriginalBodyStatus = null;
    }
}
