using Content.Shared.Weapons.Ranged.Components;

namespace Content.Shared.Weapons.Ranged.Systems;

public abstract partial class SharedGunSystem
{
    public void ShootExecution(Entity<GunComponent> weapon, EntityUid user, EntityUid target)
    {
        if (_netManager.IsClient)
            return;

        // Shot listeners read the selected target when they prepare the ammunition.
        var previousTarget = weapon.Comp.Target;
        weapon.Comp.Target = target;
        try
        {
            AttemptShoot(user, weapon, weapon.Comp, executionTarget: target);
        }
        finally
        {
            weapon.Comp.Target = previousTarget;
        }
    }
}
