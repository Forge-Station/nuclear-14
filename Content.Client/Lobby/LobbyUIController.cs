using System.Linq;
using Content.Client._NC.Sponsor;
using Content.Client.Humanoid;
using Content.Client.Inventory;
using Content.Client.Lobby.UI;
using Content.Client.Players.PlayTimeTracking;
using Content.Client.Station;
using Content.Shared.CCVar;
using Content.Shared.Clothing.Loadouts.Prototypes;
using Content.Shared.Clothing.Loadouts.Systems;
using Content.Shared.GameTicking;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Content.Shared.Traits;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Client.State;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Utility;
using static Content.Shared.Humanoid.SharedHumanoidAppearanceSystem;
using CharacterSetupGui = Content.Client.Lobby.UI.CharacterSetupGui;
using HumanoidProfileEditor = Content.Client.Lobby.UI.HumanoidProfileEditor;


namespace Content.Client.Lobby;

public sealed partial class LobbyUIController : UIController, IOnStateEntered<LobbyState>, IOnStateExited<LobbyState>
{
    [Dependency] private IClientPreferencesManager _preferencesManager = default!;
    [Dependency] private IConfigurationManager _configurationManager = default!;
    [Dependency] private IFileDialogManager _dialogManager = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IResourceCache _resourceCache = default!;
    [Dependency] private IStateManager _stateManager = default!;
    [Dependency] private JobRequirementsManager _requirements = default!;
    [Dependency] private MarkingManager _markings = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private JobRequirementsManager _jobRequirements = default!;
    [Dependency] private SponsorManager _sponsorMan = default!; // Forge-Change
    [UISystemDependency] private readonly HumanoidAppearanceSystem _humanoid = default!;
    [UISystemDependency] private readonly ClientInventorySystem _inventory = default!;
    [UISystemDependency] private readonly SharedLoadoutSystem _loadouts = default!;
    [UISystemDependency] private readonly StationSpawningSystem _stationSpawning = default!;

    // #Forge-Change-Start
    [UISystemDependency] private readonly Content.Client._RMC14.Roles.Ranks.RankSystem _ranks = default!;
    // #Forge-Change-End

    private CharacterSetupGui? _characterSetup;
    private HumanoidProfileEditor? _profileEditor;

    /// This is the character preview panel in the chat. This should only update if their character updates
    private LobbyCharacterPreviewPanel? PreviewPanel => GetLobbyPreview();

    /// This is the modified profile currently being edited
    private HumanoidCharacterProfile? EditedProfile => _profileEditor?.Profile;
    private int? EditedSlot => _profileEditor?.CharacterSlot;


    public override void Initialize()
    {
        base.Initialize();

        _prototypeManager.PrototypesReloaded += OnPrototypesReloaded;
        _preferencesManager.OnServerDataLoaded += PreferencesDataLoaded;
        _requirements.Updated += OnRequirementsUpdated;

        _configurationManager.OnValueChanged(CCVars.FlavorText, _ => _profileEditor?.RefreshFlavorText());
        _configurationManager.OnValueChanged(CCVars.GameRoleTimers, _ => RefreshProfileEditor());
        _configurationManager.OnValueChanged(CCVars.GameRoleWhitelist, _ => RefreshProfileEditor());

        _preferencesManager.OnServerDataLoaded += PreferencesDataLoaded;
    }

    public void OnStateEntered(LobbyState state)
    {
        _ranks.PreferencesUpdated += UpdateLobbyRank; // #Forge-Change
        PreviewPanel?.SetLoaded(_preferencesManager.ServerDataLoaded);
        ReloadCharacterSetup();
    }

    public void OnStateExited(LobbyState state)
    {
        // #Forge-Change-Start
        // Disconnect can shut down entity systems before the lobby exits.
        if (_ranks != null)
            _ranks.PreferencesUpdated -= UpdateLobbyRank;
        // #Forge-Change-End
        PreviewPanel?.SetLoaded(false);
        _characterSetup?.Dispose();
        _profileEditor?.Dispose();
        _characterSetup = null;
        _profileEditor = null;
    }


    private void PreferencesDataLoaded()
    {
        PreviewPanel?.SetLoaded(true);

        if (_stateManager.CurrentState is not LobbyState)
            return;

        ReloadCharacterSetup();
    }

    private LobbyCharacterPreviewPanel? GetLobbyPreview()
    {
        return _stateManager.CurrentState is LobbyState lobby ? lobby.Lobby?.CharacterPreview : null;
    }

    private void OnRequirementsUpdated()
    {
        if (_profileEditor == null)
            return;

        _profileEditor.RefreshAntags();
        _profileEditor.RefreshJobs();
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs obj)
    {
        if (_profileEditor == null)
            return;

        if (obj.WasModified<SpeciesPrototype>())
            _profileEditor.RefreshSpecies();

        if (obj.WasModified<AntagPrototype>())
            _profileEditor.RefreshAntags();

        if (obj.WasModified<JobPrototype>()
            || obj.WasModified<DepartmentPrototype>())
        { // #Forge-Change-Start
            RefreshLobbyPreview();
            _profileEditor.RefreshJobs();
        } // #Forge-Change-End

        if (obj.WasModified<TraitPrototype>())
            _profileEditor.UpdateTraits(null, true);

        if (obj.WasModified<LoadoutPrototype>())
            _profileEditor.UpdateLoadouts(null, true);
    }


    /// Reloads every single character setup control
    public void ReloadCharacterSetup()
    {
        RefreshLobbyPreview();
        var (characterGui, profileEditor) = EnsureGui();
        characterGui.ReloadCharacterPickers();
        profileEditor.SetProfile(
            (HumanoidCharacterProfile?) _preferencesManager.Preferences?.SelectedCharacter,
            _preferencesManager.Preferences?.SelectedCharacterIndex);
    }

    /// Refreshes the character preview in the lobby chat
    private void RefreshLobbyPreview()
    {
        if (PreviewPanel == null)
            return;

        // Get selected character, load it, then set it
        var character = _preferencesManager.Preferences?.SelectedCharacter;

        if (character is not HumanoidCharacterProfile humanoid)
        {
            PreviewPanel.SetSprite(EntityUid.Invalid);
            PreviewPanel.SetSummaryText(string.Empty);
            return;
        }

        var dummy = LoadProfileEntity(humanoid, true, true);
        PreviewPanel.SetSprite(dummy);
        // #Forge-Change-Start
        var job = GetPreferredJob(humanoid);
        PreviewPanel.SetSummaryText(humanoid.Summary, JobSummary(job));
        // #Forge-Change-End
    }

    // #Forge-Change-Start
    private void UpdateLobbyRank()
    {
        if (PreviewPanel is { } preview &&
            _preferencesManager.Preferences?.SelectedCharacter is HumanoidCharacterProfile profile)
            preview.SetSummaryText(profile.Summary, JobSummary(GetPreferredJob(profile)));
    }

    internal string JobSummary(JobPrototype job)
    {
        if (_ranks.GetPreference(job.ID) is { } id &&
            _prototypeManager.TryIndex<Content.Shared._RMC14.Roles.Ranks.RankPrototype>(id, out var rank))
            return $"{job.LocalizedName} · {Loc.GetString(rank.Name)}";

        return job.LocalizedName;
    }
    // #Forge-Change-End

    private void RefreshProfileEditor()
    {
        _profileEditor?.RefreshAntags();
        _profileEditor?.RefreshJobs();
    }

    private void SaveProfile()
    {
        DebugTools.Assert(EditedProfile != null);

        if (EditedProfile == null || EditedSlot == null)
            return;

        var selected = _preferencesManager.Preferences?.SelectedCharacterIndex;
        if (selected == null)
            return;

        _preferencesManager.UpdateCharacter(EditedProfile, EditedSlot.Value);
        ReloadCharacterSetup();
    }

    private (CharacterSetupGui, HumanoidProfileEditor) EnsureGui()
    {
        var sheet = (_stateManager.CurrentState as LobbyState)?.Lobby?.CharacterSetupState.Stylesheet; // #Forge-Change
        if (_characterSetup != null && _profileEditor != null)
        {
            _characterSetup.ApplyTheme(sheet); // #Forge-Change
            _characterSetup.Visible = true;
            _profileEditor.Visible = true;
            return (_characterSetup, _profileEditor);
        }

        _profileEditor = new HumanoidProfileEditor(
            _preferencesManager,
            _configurationManager,
            EntityManager,
            _dialogManager,
            _playerManager,
            _prototypeManager,
            _resourceCache, // Forge-Change
            _requirements,
            _markings,
            _random,
            _sponsorMan); // Forge-Change

        _characterSetup = new CharacterSetupGui(EntityManager, _prototypeManager, _resourceCache, _preferencesManager, _profileEditor);

        _characterSetup.ApplyTheme(sheet); // #Forge-Change
        _characterSetup.CloseButton.OnPressed += _ =>
        {
            // Reset sliders etc.
            _profileEditor.SetProfile(null, null);
            _profileEditor.Visible = false;
            if (_stateManager.CurrentState is LobbyState lobbyGui)
            {
                lobbyGui.SwitchState(LobbyGui.LobbyGuiState.Default);
            }
        };

        _profileEditor.Save += SaveProfile;

        _characterSetup.SelectCharacter += args =>
        {
            _preferencesManager.SelectCharacter(args);
            ReloadCharacterSetup();
        };

        _characterSetup.DeleteCharacter += args =>
        {
            _preferencesManager.DeleteCharacter(args);

            if (EditedSlot == args)
                // Reload everything
                ReloadCharacterSetup();
            else
                // Only need to reload character pickers
                _characterSetup?.ReloadCharacterPickers();
        };

        if (_stateManager.CurrentState is LobbyState lobby)
            lobby.Lobby?.CharacterSetupState.AddChild(_characterSetup);

        return (_characterSetup, _profileEditor);
    }

    #region Helpers

    /// Gets the highest priority job for the profile.
    public JobPrototype GetPreferredJob(HumanoidCharacterProfile profile)
    {
        var highPriorityJob = profile.JobPriorities.FirstOrDefault(p => p.Value == JobPriority.High).Key;
        // #Forge-Change-Start
        return highPriorityJob != null && _prototypeManager.TryIndex<JobPrototype>(highPriorityJob, out var job)
            ? job
            : _prototypeManager.Index<JobPrototype>(SharedGameTicker.FallbackOverflowJob);
        // #Forge-Change-End
    }

    public void RemoveDummyClothes(EntityUid dummy)
    {
        if (!_inventory.TryGetSlots(dummy, out var slots))
            return;

        foreach (var slot in slots)
            if (_inventory.TryUnequip(dummy, slot.Name, out var unequippedItem, silent: true, force: true, reparent: false))
                EntityManager.DeleteEntity(unequippedItem.Value);
    }

    /// Applies the specified job's clothes to the dummy.
    public void GiveDummyJobClothes(EntityUid dummy, JobPrototype job, HumanoidCharacterProfile profile)
    {
        if (!_inventory.TryGetSlots(dummy, out var slots)
            || job.StartingGear == null)
            return;

        var gear = _prototypeManager.Index<StartingGearPrototype>(job.StartingGear);
        gear = _stationSpawning.ApplySubGear(gear, profile, job);

        foreach (var slot in slots)
        {
            var itemType = gear.GetGear(slot.Name, profile);

            if (_inventory.TryUnequip(dummy, slot.Name, out var unequippedItem, silent: true, force: true, reparent: false))
                EntityManager.DeleteEntity(unequippedItem.Value);

            if (itemType == string.Empty)
                continue;

            var item = EntityManager.Spawn(itemType, MapCoordinates.Nullspace);
            _inventory.TryEquip(dummy, item, slot.Name, true, true);
        }
    }

    /// Applies loadouts to the dummy.
    public void GiveDummyLoadout(EntityUid dummy, JobPrototype job, HumanoidCharacterProfile profile)
    {
        _loadouts.ApplyCharacterLoadout(dummy, job, profile, _jobRequirements.GetRawPlayTimeTrackers(), _jobRequirements.IsWhitelisted(), out _);
    }

    /// Loads the profile onto a dummy entity
    public EntityUid LoadProfileEntity(HumanoidCharacterProfile? humanoid, bool jobClothes, bool loadouts)
    {
        EntityUid dummyEnt;

        // #Forge-Change-Start: port of Space Wizards #33763 (PJB3005), adapted to our loadout API.
        if (humanoid != null && jobClothes)
        {
            var previewJob = GetPreferredJob(humanoid);
            var previewEntity = previewJob.JobPreviewEntity ?? (EntProtoId?) previewJob.JobEntity;
            if (previewEntity != null)
                return EntityManager.SpawnEntity(previewEntity, MapCoordinates.Nullspace);
        }
        // #Forge-Change-End

        if (humanoid is not null)
        {
            var dummy = _prototypeManager.Index<SpeciesPrototype>(humanoid.Species).DollPrototype;
            dummyEnt = EntityManager.Spawn(dummy, MapCoordinates.Nullspace);
        }
        else
            dummyEnt = EntityManager.Spawn(
                _prototypeManager.Index<SpeciesPrototype>(DefaultSpecies).DollPrototype,
                MapCoordinates.Nullspace);

        _humanoid.LoadProfile(dummyEnt, humanoid);

        if (humanoid != null)
        {
            var job = GetPreferredJob(humanoid);
            if (jobClothes)
                GiveDummyJobClothes(dummyEnt, job, humanoid);
            if (loadouts)
                GiveDummyLoadout(dummyEnt, job, humanoid);
        }

        return dummyEnt;
    }

    #endregion
}
