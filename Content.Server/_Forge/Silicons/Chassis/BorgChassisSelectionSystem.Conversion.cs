using System.Linq;
using Content.Server.Radio.EntitySystems;
using Content.Server.Silicons.Borgs;
using Content.Server.Silicons.Laws;
using Content.Shared._Forge.Silicons.Chassis;
using Content.Shared.Access.Components;
using Content.Shared.Damage;
using Content.Shared.Emag.Components;
using Content.Shared.Item.ItemToggle;
using Content.Shared.NameIdentifier;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Systems;
using Content.Shared.PowerCell.Components;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.StatusEffect;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Timing;

namespace Content.Server._Forge.Silicons.Chassis;

public sealed partial class BorgChassisSelectionSystem
{
    [Dependency] private readonly BorgSystem _borg = default!;
    [Dependency] private readonly SharedContainerSystem _containers = default!;
    [Dependency] private readonly DamageableSystem _damage = default!;
    [Dependency] private readonly SiliconLawSystem _laws = default!;
    [Dependency] private readonly MetaDataSystem _metadata = default!;
    [Dependency] private readonly RadioDeviceSystem _radio = default!;
    [Dependency] private readonly ItemToggleSystem _toggle = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;
    [Dependency] private readonly NpcFactionSystem _factions = default!;
    [Dependency] private readonly PullingSystem _pulling = default!;
    [Dependency] private readonly ISerializationManager _serialization = default!;
    [Dependency] private readonly StatusEffectsSystem _status = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    private EntityUid? ConvertChassis(EntityUid source, EntityUid brain, BorgChassisProfilePrototype profile,
        IReadOnlyList<EntProtoId>? modules)
    {
        var target = Spawn(profile.Entity, _transform.GetMapCoordinates(source),
            rotation: _transform.GetWorldRotation(source));
        if (!TryComp<BorgChassisComponent>(target, out var targetChassis))
        {
            QueueDel(target);
            return null;
        }

        // Validate the complete loadout before touching the player's brain, cell or original body.
        if (modules != null)
        {
            _borg.DisableAllModules(target);
            _containers.CleanContainer(targetChassis.ModuleContainer);
            foreach (var id in modules)
            {
                var module = Spawn(id, Transform(target).Coordinates);
                if (!_borg.CanInsertModule(target, module, targetChassis) ||
                    !_containers.Insert(module, targetChassis.ModuleContainer))
                {
                    QueueDel(module);
                    QueueDel(target);
                    return null;
                }
            }
        }

        // Generated brains and cells are placeholders; keep the player's original entities instead.
        _containers.CleanContainer(targetChassis.BrainContainer);
        if (!_containers.CanInsert(brain, targetChassis.BrainContainer))
        {
            QueueDel(target);
            return null;
        }

        if (TryComp<PowerCellSlotComponent>(target, out var targetSlot) &&
            _containers.TryGetContainer(target, targetSlot.CellSlotId, out var targetCell))
        {
            _containers.CleanContainer(targetCell);
            if (TryComp<PowerCellSlotComponent>(source, out var sourceSlot) &&
                _containers.TryGetContainer(source, sourceSlot.CellSlotId, out var sourceCell))
                foreach (var cell in sourceCell.ContainedEntities.ToArray())
                    _containers.Insert(cell, targetCell, force: true);
        }

        TransferIdentity(source, target);
        var laws = _laws.GetLaws(source).Clone();
        _laws.SetLaws(laws.Laws, target);
        _laws.GetLaws(target).ObeysTo = laws.ObeysTo;
        _radio.CopyChassisRadioSettings(source, target);
        if (TryComp<DamageableComponent>(source, out var damage) &&
            TryComp<DamageableComponent>(target, out var targetDamage))
            _damage.SetDamage(target, targetDamage, new DamageSpecifier(damage.Damage));

        // Borg container events move the mind through the original brain into its new body.
        _containers.Insert(brain, targetChassis.BrainContainer, force: true);
        if (_toggle.IsActivated(target))
            _borg.InstallAllModules(target);
        TransferStatusEffects(source, target);
        if (TryComp<PullableComponent>(source, out var pulled) && pulled.Puller is { } puller)
            _pulling.TryStartPull(puller, target);
        if (TryComp<PullerComponent>(source, out var pulling) && pulling.Pulling is { } dragged)
            _pulling.TryStartPull(target, dragged);
        if (TryComp<PhysicsComponent>(source, out var sourcePhysics) &&
            TryComp<PhysicsComponent>(target, out var targetPhysics))
        {
            _physics.SetLinearVelocity(target, sourcePhysics.LinearVelocity, body: targetPhysics);
            _physics.SetAngularVelocity(target, sourcePhysics.AngularVelocity, body: targetPhysics);
        }
        return target;
    }

    private void TransferIdentity(EntityUid source, EntityUid target)
    {
        _metadata.SetEntityName(target, Name(source));
        if (TryComp<NameIdentifierComponent>(source, out var original) &&
            TryComp<NameIdentifierComponent>(target, out var replacement))
        {
            // Exchange reservations: deleting the old body must return the new, unused ID to the pool.
            (original.Group, replacement.Group) = (replacement.Group, original.Group);
            (original.Identifier, replacement.Identifier) = (replacement.Identifier, original.Identifier);
            (original.FullIdentifier, replacement.FullIdentifier) = (replacement.FullIdentifier, original.FullIdentifier);
            Dirty(source, original);
            Dirty(target, replacement);
        }
        if (TryComp<AccessComponent>(source, out var access))
            CopyComp(source, target, access);
        if (TryComp<NpcFactionMemberComponent>(source, out var affiliation))
        {
            var copied = CopyComp(source, target, affiliation);
            foreach (var friendly in affiliation.ExceptionalFriendlies)
                _factions.AddFriendlyEntity(target, friendly, copied);
        }
        // Set the body marker before installing the brain so native mind events restore its antagonist role.
        if (HasComp<EmaggedComponent>(source))
            EnsureComp<EmaggedComponent>(target);
    }

    private void TransferStatusEffects(EntityUid source, EntityUid target)
    {
        if (!TryComp<StatusEffectsComponent>(source, out var effects))
            return;

        foreach (var (key, effect) in effects.ActiveEffects)
        {
            var remaining = effect.Cooldown.Item2 - _timing.CurTime;
            if (remaining <= TimeSpan.Zero)
                continue;

            if (effect.RelevantComponent is { } name && _factory.TryGetRegistration(name, out var registration) &&
                EntityManager.TryGetComponent(source, registration.Idx, out var component))
            {
                var copy = (Component) _serialization.CreateCopy(component, notNullableOverride: true);
                _status.TryAddStatusEffect(target, key, remaining, effect.CooldownRefresh, copy);
            }
            else
                _status.TryAddStatusEffect(target, key, remaining, effect.CooldownRefresh);
        }
    }
}
