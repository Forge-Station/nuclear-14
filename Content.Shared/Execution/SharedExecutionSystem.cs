using Content.Shared.ActionBlocker;
// #Forge-Change-Start
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Weapons.Ranged.Systems;
using Content.Shared.Wieldable;
// #Forge-Change-End
using Content.Shared.Chat;
using Content.Shared.CombatMode;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Interaction.Events;
using Content.Shared.Mind;
using Content.Shared.Tag;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Player;
using Robust.Shared.Audio.Systems;

namespace Content.Shared.Execution;

/// <summary>
///     Verb for violently murdering cuffed creatures.
/// </summary>
public sealed class SharedExecutionSystem : EntitySystem
{
    // #Forge-Change-Start
    [Dependency] private readonly SharedGunSystem _guns = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;
    [Dependency] private readonly WieldableSystem _wieldable = default!;
    // #Forge-Change-End
    [Dependency] private readonly ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedSuicideSystem _suicide = default!;
    [Dependency] private readonly SharedCombatModeSystem _combat = default!;
    [Dependency] private readonly SharedExecutionSystem _execution = default!;
    [Dependency] private readonly SharedMeleeWeaponSystem _melee = default!;
    [Dependency] private readonly SharedMindSystem _mind = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly TagSystem _tag = default!;
    [Dependency] private readonly ItemSlotsSystem _itemSlots = default!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ExecutionComponent, GetVerbsEvent<UtilityVerb>>(OnGetInteractionsVerbs);
        SubscribeLocalEvent<ExecutionComponent, GetMeleeDamageEvent>(OnGetMeleeDamage);
        SubscribeLocalEvent<ExecutionComponent, SuicideByEnvironmentEvent>(OnSuicideByEnvironment);
        SubscribeLocalEvent<ExecutionComponent, ExecutionDoAfterEvent>(OnExecutionDoAfter);
    }

    private void OnGetInteractionsVerbs(EntityUid uid, ExecutionComponent comp, GetVerbsEvent<UtilityVerb> args)
    {
        if (args.Hands == null || args.Using != uid || !args.CanAccess || !args.CanInteract) // #Forge-Change
            return;

        var attacker = args.User;
        var weapon = uid; // #Forge-Change
        var victim = args.Target;

        if (!CanBeExecuted(victim, attacker, weapon))
            return;

        // #Forge-Change-Start
        var shoot = HasComp<GunComponent>(weapon);
        if (!shoot && !HasComp<MeleeWeaponComponent>(weapon))
            return;

        var needsWield = shoot && _wieldable.RequiresWieldToShoot(weapon, attacker);
        // #Forge-Change-End
        UtilityVerb verb = new()
        {
            Act = () => TryStartExecutionDoAfter(weapon, victim, attacker, comp),
            Impact = LogImpact.High,
            Text = Loc.GetString("execution-verb-name"),
            // #Forge-Change-Start
            Disabled = needsWield,
            Message = needsWield
                ? Loc.GetString("wieldable-component-requires", ("item", weapon))
                : Loc.GetString("execution-verb-message"),
            // #Forge-Change-End
        };

        args.Verbs.Add(verb);
    }

    private void TryStartExecutionDoAfter(EntityUid weapon, EntityUid victim, EntityUid attacker, ExecutionComponent comp)
    {
        if (!CanBeExecuted(victim, attacker, weapon))
            return;

        // #Forge-Change-Start
        var shoot = HasComp<GunComponent>(weapon);
        if (shoot && !CanAimExecutionShot(weapon, attacker, victim))
            return;

        var after = new ExecutionDoAfterEvent { Shoot = shoot };
        var doAfter = new DoAfterArgs(EntityManager, attacker, comp.DoAfterDuration, after, weapon, target: victim,
            used: weapon)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            MultiplyDelay = !shoot,
            DistanceThreshold = shoot ? SharedInteractionSystem.InteractionRange : null,
        };

        if (!shoot)
            ShowMeleeStartPopup(comp, attacker, victim, weapon);

        if (!_doAfter.TryStartDoAfter(doAfter) || !shoot)
            return;

        var message = attacker == victim ? "gun-execution-start-self" : "gun-execution-start";
        _popup.PopupPredicted(Loc.GetString(message, ("user", Identity.Entity(attacker, EntityManager)),
            ("target", Identity.Entity(victim, EntityManager))), attacker, attacker);
        // #Forge-Change-End
    }

    // #Forge-Change
    private void ShowMeleeStartPopup(ExecutionComponent comp, EntityUid attacker, EntityUid victim, EntityUid weapon)
    {
        if (attacker == victim)
        {
            ShowExecutionInternalPopup(comp.InternalSelfExecutionMessage, attacker, victim, weapon);
            ShowExecutionExternalPopup(comp.ExternalSelfExecutionMessage, attacker, victim, weapon);
        }
        else
        {
            ShowExecutionInternalPopup(comp.InternalMeleeExecutionMessage, attacker, victim, weapon);
            ShowExecutionExternalPopup(comp.ExternalMeleeExecutionMessage, attacker, victim, weapon);
        }
    }

    // #Forge-Change-Start
    private bool CanAimExecutionShot(EntityUid weapon, EntityUid attacker, EntityUid victim)
    {
        return _guns.TryGetGun(attacker, out var held, out _) && held == weapon &&
            !_wieldable.RequiresWieldToShoot(weapon, attacker) &&
            _interaction.InRangeAndAccessible(attacker, victim);
    }
    // #Forge-Change-End

    public bool CanBeExecuted(EntityUid victim, EntityUid attacker, EntityUid weapon)
    {
        // No point executing someone if they can't take damage
        if (!HasComp<DamageableComponent>(victim))
            return false;

        // You can't execute something that cannot die
        if (!TryComp<MobStateComponent>(victim, out var mobState))
            return false;

        // You're not allowed to execute dead people (no fun allowed)
        if (_mobState.IsDead(victim, mobState))
            return false;

        // You must be able to attack people to execute
        if (!_actionBlocker.CanAttack(attacker, victim))
            return false;

        // The victim must be incapacitated to be executed
        if (victim != attacker && _actionBlocker.CanInteract(victim, null))
            return false;

        // All checks passed
        return true;
    }

    private void OnGetMeleeDamage(Entity<ExecutionComponent> entity, ref GetMeleeDamageEvent args)
    {
        if (!TryComp<MeleeWeaponComponent>(entity, out var melee) || !entity.Comp.Executing)
            return;

        var bonus = melee.Damage * entity.Comp.DamageMultiplier - melee.Damage;
        args.Damage += bonus;
        args.ResistanceBypass = true;
    }

    private void OnSuicideByEnvironment(Entity<ExecutionComponent> entity, ref SuicideByEnvironmentEvent args)
    {
        if (!entity.Comp.UseForSuicide || !TryComp<MeleeWeaponComponent>(entity, out var melee)) // #Forge-Change
            return;

        string? internalMsg = entity.Comp.CompleteInternalSelfExecutionMessage;
        string? externalMsg = entity.Comp.CompleteExternalSelfExecutionMessage;

        if (!TryComp<DamageableComponent>(args.Victim, out var damageableComponent))
            return;

        ShowExecutionInternalPopup(internalMsg, args.Victim, args.Victim, entity, false);
        ShowExecutionExternalPopup(externalMsg, args.Victim, args.Victim, entity);
        _audio.PlayPredicted(melee.SoundHit, args.Victim, args.Victim);
        _suicide.ApplyLethalDamage((args.Victim, damageableComponent), melee.Damage);
        args.Handled = true;
    }

    private void ShowExecutionInternalPopup(string locString, EntityUid attacker, EntityUid victim, EntityUid weapon, bool predict = true)
    {
        if (predict)
        {
            _popup.PopupClient(
               Loc.GetString(locString, ("attacker", attacker), ("victim", victim), ("weapon", weapon)),
               attacker,
               attacker,
               PopupType.MediumCaution
               );
        }
        else
        {
            _popup.PopupEntity(
               Loc.GetString(locString, ("attacker", attacker), ("victim", victim), ("weapon", weapon)),
               attacker,
               attacker,
               PopupType.MediumCaution
               );
        }
    }

    private void ShowExecutionExternalPopup(string locString, EntityUid attacker, EntityUid victim, EntityUid weapon)
    {
        _popup.PopupEntity(
            Loc.GetString(locString, ("attacker", attacker), ("victim", victim), ("weapon", weapon)),
            attacker,
            Filter.PvsExcept(attacker),
            true,
            PopupType.MediumCaution
            );
    }

    private void OnExecutionDoAfter(Entity<ExecutionComponent> entity, ref ExecutionDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Used == null || args.Target == null)
            return;

        var attacker = args.User;
        var victim = args.Target.Value;
        var weapon = args.Used.Value;

        if (!_execution.CanBeExecuted(victim, attacker, weapon))
            return;

        // #Forge-Change-Start
        if (args.Shoot)
        {
            if (TryComp<GunComponent>(weapon, out var gun) && CanAimExecutionShot(weapon, attacker, victim))
                _guns.ShootExecution((weapon, gun), attacker, victim);

            args.Handled = true;
            return;
        }

        if (!TryComp<MeleeWeaponComponent>(entity, out var meleeWeaponComp))
            return;
        // #Forge-Change-End

        // This is needed so the melee system does not stop it.
        var prev = _combat.IsInCombatMode(attacker);
        _combat.SetInCombatMode(attacker, true);
        entity.Comp.Executing = true;

        var internalMsg = entity.Comp.CompleteInternalMeleeExecutionMessage;
        var externalMsg = entity.Comp.CompleteExternalMeleeExecutionMessage;

        if (attacker == victim)
        {
            var suicideEvent = new SuicideEvent(victim);
            RaiseLocalEvent(victim, suicideEvent);

            var suicideGhostEvent = new SuicideGhostEvent(victim);
            RaiseLocalEvent(victim, suicideGhostEvent);
        }
        else
            _melee.AttemptLightAttack(attacker, weapon, meleeWeaponComp, victim);

        _combat.SetInCombatMode(attacker, prev);
        entity.Comp.Executing = false;
        args.Handled = true;

        if (attacker != victim)
        {
            _execution.ShowExecutionInternalPopup(internalMsg, attacker, victim, entity);
            _execution.ShowExecutionExternalPopup(externalMsg, attacker, victim, entity);
        }
    }
}
