using Content.Server.Atmos.Rotting;
using Content.Server.Cuffs;
using Content.Server.Humanoid;
using Content.Shared.Movement.Systems;


namespace Content.Server._NC.Trade;


public sealed partial class NcContractSystem : EntitySystem
{
    [Dependency] private CuffableSystem _contractGhostRoleCuffs = default!;
    [Dependency] private HumanoidAppearanceSystem _contractGhostRoleHumanoid = default!;
    [Dependency] private MovementSpeedModifierSystem _contractGhostRoleMovement = default!;
    [Dependency] private RottingSystem _contractGhostRoleRotting = default!;
}
