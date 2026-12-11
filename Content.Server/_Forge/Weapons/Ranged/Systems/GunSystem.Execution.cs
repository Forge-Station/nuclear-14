using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.Mobs.Components;

namespace Content.Server.Weapons.Ranged.Systems;

public sealed partial class GunSystem
{
    [Dependency] private readonly SharedSuicideSystem _suicide = default!;

    internal DamageSpecifier? ApplyShotDamage(EntityUid target, DamageSpecifier? damage, EntityUid? shooter,
        bool lethalExecution, bool ignoreResistances = false)
    {
        if (lethalExecution &&
            HasComp<MobThresholdsComponent>(target) &&
            TryComp<DamageableComponent>(target, out var damageable))
            return _suicide.ApplyLethalDamage((target, damageable), damage ?? new DamageSpecifier(), shooter);

        return damage == null ? null : Damageable.TryChangeDamage(target, damage, ignoreResistances, origin: shooter);
    }
}
