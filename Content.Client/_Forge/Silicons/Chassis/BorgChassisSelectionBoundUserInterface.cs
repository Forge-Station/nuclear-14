using Content.Shared._Forge.Silicons.Chassis;
using Robust.Client.UserInterface;

namespace Content.Client._Forge.Silicons.Chassis;

public sealed class BorgChassisSelectionBoundUserInterface(EntityUid owner, Enum uiKey)
    : BoundUserInterface(owner, uiKey)
{
    protected override void Open()
    {
        base.Open();

        if (!EntMan.TryGetComponent<BorgChassisSelectionComponent>(Owner, out var selection))
            return;

        var window = this.CreateWindow<BorgChassisSelectionWindow>();
        window.SetProfiles(selection.Profiles);
        window.Confirmed += (profile, modules, name) => SendMessage(new SelectBorgChassisMessage(profile, modules, name));
    }
}
