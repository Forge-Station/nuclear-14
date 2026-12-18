using System.Linq;
using Content.Server.Actions;
using Content.Server.Administration.Logs;
using Content.Server.Clothing.Systems;
using Content.Server.Light.EntitySystems;
using Content.Server.Popups;
using Content.Server.Silicons.Borgs;
using Content.Server.Speech.EntitySystems;
using Content.Shared._Forge.Silicons.Chassis;
using Content.Shared.Actions;
using Content.Shared.CombatMode;
using Content.Shared.Database;
using Content.Shared.Mobs.Systems;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Server._Forge.Silicons.Chassis;

/// <summary>
/// One-time selection of a complete existing player preset, rather than a visual skin.
/// Menu/action pattern adapted from Space Wizards' BorgSwitchableTypeSystem.
/// </summary>
public sealed partial class BorgChassisSelectionSystem : EntitySystem
{
    [Dependency] private readonly ActionsSystem _actions = default!;
    [Dependency] private readonly IAdminLogManager _adminLog = default!;
    [Dependency] private readonly IComponentFactory _factory = default!;
    [Dependency] private readonly LoadoutSystem _loadouts = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly PopupSystem _popup = default!;
    [Dependency] private readonly IPrototypeManager _prototypes = default!;
    [Dependency] private readonly UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BorgChassisSelectionComponent, MapInitEvent>(OnMapInit,
            after: new[] { typeof(ActionGrantSystem), typeof(IntrinsicUISystem), typeof(HandheldLightSystem),
                typeof(VocalSystem), typeof(SharedCombatModeSystem) });
        SubscribeLocalEvent<BorgChassisSelectionComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<BorgChassisSelectionComponent, SelectBorgChassisActionEvent>(OnAction);
        SubscribeLocalEvent<BorgChassisSelectionComponent, SelectBorgChassisMessage>(OnSelect);
    }

    private void OnMapInit(Entity<BorgChassisSelectionComponent> ent, ref MapInitEvent args)
    {
        if (ent.Comp.SelectedProfile != null)
            return;

        // Removed providers may still create actions during MapInit after their earlier shutdown.
        foreach (var action in _actions.GetActions(ent).ToArray())
            _actions.RemoveAction(ent, action.Id);
        _actions.AddAction(ent, ref ent.Comp.SelectActionEntity, ent.Comp.SelectAction);
    }

    private void OnShutdown(Entity<BorgChassisSelectionComponent> ent, ref ComponentShutdown args)
    {
        _actions.RemoveAction(ent.Comp.SelectActionEntity);
    }

    private void OnAction(Entity<BorgChassisSelectionComponent> ent, ref SelectBorgChassisActionEvent args)
    {
        if (args.Handled || args.Performer != ent.Owner || ent.Comp.SelectedProfile != null)
            return;

        args.Handled = true;
        _ui.TryToggleUi(ent.Owner, BorgChassisSelectionUiKey.Key, args.Performer);
    }

    private void OnSelect(Entity<BorgChassisSelectionComponent> ent, ref SelectBorgChassisMessage args)
    {
        if (TrySelectChassis(ent.Owner, args.Actor, args.Profile, args.Modules, args.Name) == null)
            _popup.PopupEntity(Loc.GetString("forge-borg-chassis-unavailable"), ent, args.Actor);
    }

    /// <returns>The selected body, or null when the request is invalid.</returns>
    public EntityUid? TrySelectChassis(EntityUid uid, EntityUid actor, ProtoId<BorgChassisProfilePrototype> profileId,
        IReadOnlyList<EntProtoId>? modules = null, string? name = null)
    {
        if (uid != actor || TerminatingOrDeleted(uid) ||
            !TryComp<BorgChassisSelectionComponent>(uid, out var selection) ||
            selection.SelectedProfile != null || !selection.Profiles.Contains(profileId) ||
            !_prototypes.TryIndex(profileId, out var profile) ||
            !TryComp<BorgChassisComponent>(uid, out var chassis) || !_mobState.IsAlive(uid))
            return null;

        if (chassis.BrainEntity is not { } brain || _containers.IsEntityInContainer(uid))
            return null;

        if (!string.IsNullOrWhiteSpace(name) && !BorgSystem.IsValidBorgName(name))
            return null;

        if (modules != null &&
            (!_prototypes.Index(profile.Entity).TryGetComponent(out BorgChassisComponent? preset, _factory) ||
                modules.Count > preset.MaxModules || modules.Distinct().Count() != modules.Count ||
                modules.Any(module => !profile.AvailableModules.Contains(module))))
            return null;

        var converted = ConvertChassis(uid, brain, profile, modules);
        if (converted == null)
            return null;
        var result = converted.Value;
        if (!string.IsNullOrWhiteSpace(name))
            _borg.SetBorgName(result, result, name);

        selection.SelectedProfile = profileId;
        Dirty(uid, selection);
        _actions.RemoveAction(uid, selection.SelectActionEntity);
        selection.SelectActionEntity = null;
        _ui.CloseUi(uid, BorgChassisSelectionUiKey.Key);

        AddComp(result, new BorgChassisSelectionComponent
        {
            Profiles = new(selection.Profiles),
            SelectedProfile = profileId,
        });
        QueueDel(uid);
        if (selection.PendingLoadout is { } loadout)
            _loadouts.ApplyCharacterLoadout(result, loadout.Job, loadout.Profile, loadout.PlayTimes, loadout.Whitelisted);

        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(actor):player} selected borg preset {profile.Entity}: {ToPrettyString(result)}");
        return result;
    }
}
