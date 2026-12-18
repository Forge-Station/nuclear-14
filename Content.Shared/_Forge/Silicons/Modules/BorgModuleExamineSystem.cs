using System.Linq;
using Content.Shared._Forge.Silicons.Chassis;
using Content.Shared.Examine;
using Content.Shared.Localizations;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Shared._Forge.Silicons.Modules;

/// <summary>
/// Adapts Space Wizards #41461 using the real chassis whitelists instead of a second, descriptive compatibility list.
/// </summary>
public sealed class BorgModuleExamineSystem : EntitySystem
{
    [Dependency] private readonly IComponentFactory _factory = default!;
    [Dependency] private readonly IPrototypeManager _prototypes = default!;
    [Dependency] private readonly EntityWhitelistSystem _whitelist = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<BorgModuleComponent, ExaminedEvent>(OnExamine);
    }

    private void OnExamine(Entity<BorgModuleComponent> ent, ref ExaminedEvent args)
    {
        var types = new List<string>();
        foreach (var profile in _prototypes.EnumeratePrototypes<BorgChassisProfilePrototype>().OrderBy(p => p.ID))
        {
            var prototype = _prototypes.Index(profile.Entity);
            if (prototype.TryGetComponent(out BorgChassisComponent? chassis, _factory) &&
                !_whitelist.IsWhitelistFail(chassis.ModuleWhitelist, ent))
                types.Add(Loc.GetString(profile.Name));
        }

        args.PushMarkup(types.Count > 0
            ? Loc.GetString("forge-borg-module-fit", ("types", ContentLocalizationManager.FormatList(types)))
            : Loc.GetString("forge-borg-module-fit-none"));
    }
}
