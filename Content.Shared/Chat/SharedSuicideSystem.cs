using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Mobs; // #Forge-Change
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems; // #Forge-Change
using Robust.Shared.Prototypes;
using System.Linq;

namespace Content.Shared.Chat;

public sealed class SharedSuicideSystem : EntitySystem
{
    [Dependency] private readonly DamageableSystem _damageableSystem = default!;
    [Dependency] private readonly MobThresholdSystem _thresholds = default!; // #Forge-Change
    [Dependency] private readonly IPrototypeManager _prototypeManager = default!;

    // #Forge-Change-Start
    /// <summary>
    /// Applies lethal damage spread out across the damage types given.
    /// </summary>
    public DamageSpecifier? ApplyLethalDamage(Entity<DamageableComponent> target, DamageSpecifier damageSpecifier,
        EntityUid? origin = null)
    {
        if (!_thresholds.TryGetThresholdForState(target, MobState.Dead, out var deathThreshold))
            return null;

        var remaining = deathThreshold.Value - target.Comp.TotalDamage;
        if (remaining <= 0)
            return null;

        var damage = new DamageSpecifier();
        foreach (var (type, amount) in damageSpecifier.DamageDict)
        {
            if (amount > 0 && type != "Structural" && target.Comp.Damage.DamageDict.ContainsKey(type))
                damage.DamageDict.Add(type, amount);
        }

        if (damage.Empty)
            damage.DamageDict.Add("Blunt", 1);

        var scale = (double) remaining / (double) damage.GetTotal();
        foreach (var (type, amount) in damage.DamageDict)
            damage.DamageDict[type] = Math.Ceiling((double) amount * scale);

        return _damageableSystem.TryChangeDamage(target, damage, true, origin: origin ?? target.Owner);
    }
    // #Forge-Change-End

    /// <summary>
    /// Applies lethal damage in a single type, specified by a single damage type.
    /// </summary>
    public void ApplyLethalDamage(Entity<DamageableComponent> target, ProtoId<DamageTypePrototype>? damageType)
    {
        if (!TryComp<MobThresholdsComponent>(target, out var mobThresholds))
            return;

        // Mob thresholds are sorted from alive -> crit -> dead,
        // grabbing the last key will give us how much damage is needed to kill a target from zero
        // The exact lethal damage amount is adjusted based on their current damage taken
        var lethalAmountOfDamage = mobThresholds.Thresholds.Keys.Last() - target.Comp.Damage.GetTotal();

        // We don't want structural damage for the same reasons listed above
        if (!_prototypeManager.TryIndex(damageType, out var damagePrototype) || damagePrototype.ID == "Structural")
        {
            Log.Error($"{nameof(SharedSuicideSystem)} could not find the damage type prototype associated with {damageType}. Falling back to Blunt");
            damagePrototype = _prototypeManager.Index<DamageTypePrototype>("Blunt");
        }

        var damage = new DamageSpecifier(damagePrototype, lethalAmountOfDamage);
        _damageableSystem.TryChangeDamage(target, damage, true, origin: target);
    }
}
