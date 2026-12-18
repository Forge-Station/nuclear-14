namespace Content.Server.Silicons.Borgs;

public sealed partial class BorgSystem
{
    // Adapted from Space Wizards #38750 to our action API.
    private void UpdateModuleTooltip(EntityUid module, EntityUid action)
    {
        var moduleName = Name(module);
        _metaData.SetEntityName(action, Loc.GetString("forge-borg-module-action-name", ("moduleName", moduleName)));
        _metaData.SetEntityDescription(action,
            Loc.GetString("forge-borg-module-action-description", ("moduleName", moduleName)));
    }
}
