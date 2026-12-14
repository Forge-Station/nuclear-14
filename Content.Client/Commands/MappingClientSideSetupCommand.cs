using Content.Client.Mapping;
using Content.Client.Markers;
using JetBrains.Annotations;
using Robust.Client.Graphics;
using Robust.Client.State;
using Robust.Shared.Console;

namespace Content.Client.Commands;

[UsedImplicitly]
internal sealed partial class MappingClientSideSetupCommand : LocalizedCommands
{
    [Dependency] private IEntitySystemManager _entitySystemManager = default!;
    [Dependency] private ILightManager _lightManager = default!;
    [Dependency] private IStateManager _stateManager = default!;

    public override string Command => "mappingclientsidesetup";

    public override string Help => LocalizationManager.GetString($"cmd-{Command}-help", ("command", Command));

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (!_lightManager.LockConsoleAccess)
        {
            _entitySystemManager.GetEntitySystem<MarkerSystem>().MarkersVisible = true;
            _lightManager.Enabled = false;
            shell.ExecuteCommand("showsubfloor");
            shell.ExecuteCommand($"zoom {1.5f}");
            shell.ExecuteCommand("scene MappingState");
        }
    }
}

