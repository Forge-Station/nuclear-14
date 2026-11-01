using Content.Shared.Actions;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Forge.Silicons.Chassis;

/// <summary>
/// One choice per chassis, preserved when its brain or controlling player changes.
/// Pattern adapted from Space Wizards' BorgSwitchableTypeComponent.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class BorgChassisSelectionComponent : Component
{
    [DataField(required: true), AutoNetworkedField]
    public List<ProtoId<BorgChassisProfilePrototype>> Profiles = new();

    [DataField, AutoNetworkedField]
    public ProtoId<BorgChassisProfilePrototype>? SelectedProfile;

    [DataField]
    public EntProtoId SelectAction = "ForgeActionSelectBorgChassis";

    [DataField]
    public EntityUid? SelectActionEntity;

    public (ProtoId<JobPrototype> Job, HumanoidCharacterProfile Profile, Dictionary<string, TimeSpan> PlayTimes,
        bool Whitelisted)? PendingLoadout;
}

public sealed partial class SelectBorgChassisActionEvent : InstantActionEvent;

[Serializable, NetSerializable]
public enum BorgChassisSelectionUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class SelectBorgChassisMessage(ProtoId<BorgChassisProfilePrototype> profile, List<EntProtoId> modules, string name)
    : BoundUserInterfaceMessage
{
    public ProtoId<BorgChassisProfilePrototype> Profile = profile;
    public List<EntProtoId> Modules = modules;
    public string Name = name;
}
