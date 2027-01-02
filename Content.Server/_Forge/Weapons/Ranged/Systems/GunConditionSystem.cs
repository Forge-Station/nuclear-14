using Content.Server._Forge.Structures.BallisticCover;
using Content.Server.Body.Systems;
using Content.Server.DoAfter;
using Content.Server.Inventory;
using Content.Server.Silicons.Borgs;
using Content.Server.Storage.EntitySystems;
using Content.Shared._Forge.Weapons.Ranged.Components;
using Content.Shared._Forge.Weapons.Ranged.Systems;
using Content.Shared.Body.Part;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.Tools.Components;
using Content.Shared.Tools.Systems;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Content.Shared.Weapons.Reflect;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Random;
using Robust.Shared.Timing;


namespace Content.Server._Forge.Weapons.Ranged.Systems;


public sealed partial class GunConditionSystem : SharedGunConditionSystem
{
    private static readonly SoundSpecifier UnjamFallbackSound = new SoundPathSpecifier("/Audio/Weapons/Guns/Cock/smg_cock.ogg");

    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private DoAfterSystem _doAfter = default!;
    [Dependency] private ItemToggleSystem _itemToggle = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedToolSystem _tool = default!;

    private EntityQuery<ItemComponent> _itemQuery;
    private EntityQuery<GunConditionComponent> _gunConditionQuery;
    private EntityQuery<DamageableComponent> _damageableQuery;
    private EntityQuery<BodyPartComponent> _bodyPartQuery;
    private EntityQuery<ProjectileComponent> _projectileQuery;
    private EntityQuery<StaminaDamageOnCollideComponent> _staminaProjectileQuery;
    private EntityQuery<GunConditionProjectileComponent> _projectileTrackerQuery;
    private EntityQuery<GunConditionRepairToolComponent> _repairToolQuery;
    private EntityQuery<WelderComponent> _welderQuery;
    private EntityQuery<ChamberMagazineAmmoProviderComponent> _chamberQuery;
    private EntityQuery<BallisticAmmoProviderComponent> _ballisticQuery;
    private EntityQuery<CannonBoostedComponent> _cannonBoostedQuery;

    private (EntityUid Target, EntityUid? Shooter, float Multiplier, GameTick Tick)? _pendingHitscan;

    public override void Initialize()
    {
        base.Initialize();

        _itemQuery = GetEntityQuery<ItemComponent>();
        _gunConditionQuery = GetEntityQuery<GunConditionComponent>();
        _damageableQuery = GetEntityQuery<DamageableComponent>();
        _bodyPartQuery = GetEntityQuery<BodyPartComponent>();
        _projectileQuery = GetEntityQuery<ProjectileComponent>();
        _staminaProjectileQuery = GetEntityQuery<StaminaDamageOnCollideComponent>();
        _projectileTrackerQuery = GetEntityQuery<GunConditionProjectileComponent>();
        _repairToolQuery = GetEntityQuery<GunConditionRepairToolComponent>();
        _welderQuery = GetEntityQuery<WelderComponent>();
        _chamberQuery = GetEntityQuery<ChamberMagazineAmmoProviderComponent>();
        _ballisticQuery = GetEntityQuery<BallisticAmmoProviderComponent>();
        _cannonBoostedQuery = GetEntityQuery<CannonBoostedComponent>();

        SubscribeLocalEvent<GunComponent, ComponentStartup>(OnGunStartup);
        SubscribeLocalEvent<GunConditionRepairToolComponent, ComponentStartup>(OnRepairToolStartup);
        SubscribeLocalEvent<GunConditionRepairToolComponent, ExaminedEvent>(OnRepairToolExamined);
        SubscribeLocalEvent<GunConditionComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<GunConditionComponent, TakeAmmoEvent>(OnTakeAmmo, after: new[] { typeof(ThrowingAmmoProviderSystem) });
        SubscribeLocalEvent<GunConditionComponent, AmmoShotEvent>(OnAmmoShot);
        SubscribeLocalEvent<GunConditionComponent, GunShotEvent>(OnGunShot);
        SubscribeLocalEvent<GunConditionComponent, InteractUsingEvent>(
            OnInteractUsing,
            before: new[] { typeof(StorageSystem), typeof(ToolRefinableSystem) });
        SubscribeLocalEvent<GunConditionComponent, GunConditionRepairDoAfterEvent>(OnRepairFinished);
        SubscribeLocalEvent<GunConditionComponent, GunConditionUnjamDoAfterEvent>(OnUnjamFinished);
        SubscribeLocalEvent<DamageableComponent, HitScanReflectAttemptEvent>(
            OnHitscanReflectAttempt,
            after: new[] { typeof(ReflectSystem), typeof(BallisticCoverSystem) });
        SubscribeLocalEvent<DamageableComponent, DamageModifyEvent>(
            OnHitscanDamageModify,
            before: new[] { typeof(ServerInventorySystem), typeof(BodySystem), typeof(BorgSystem) });
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var query = EntityQueryEnumerator<GunUnjammingComponent>();
        while (query.MoveNext(out var uid, out var unjamming))
        {
            if (_doAfter.GetStatus(unjamming.DoAfter) != DoAfterStatus.Running)
                RemCompDeferred<GunUnjammingComponent>(uid);
        }
    }

    #region Инициализация и осмотр инструментов

    private void OnGunStartup(EntityUid uid, GunComponent component, ref ComponentStartup args)
    {
        if (!_itemQuery.HasComp(uid) || _gunConditionQuery.HasComp(uid))
            return;

        EnsureComp<GunConditionComponent>(uid);
    }

    private void OnRepairToolStartup(Entity<GunConditionRepairToolComponent> ent, ref ComponentStartup args)
    {
        if (ent.Comp.Uses != 0)
            return;

        Log.Warning($"Gun condition repair tool {ent.Owner} has Uses=0 in prototype. Forcing Uses=1.");
        ent.Comp.Uses = 1;
    }

    private void OnRepairToolExamined(Entity<GunConditionRepairToolComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || ent.Comp.RepairFraction is not { } fraction)
            return;

        args.PushMarkup(Loc.GetString("gun-condition-repair-tool-examine",
            ("amount", $"{fraction * 100f:0}"),
            ("minimum", $"{ent.Comp.RepairMinimum * 100f:0}"),
            ("limit", $"{ent.Comp.RepairLimit * 100f:0}")));
        if (ent.Comp.Uses > 0)
            args.PushMarkup(Loc.GetString("gun-condition-repair-tool-uses", ("uses", ent.Comp.Uses)));
    }

    #endregion

    #region Стрельба, урон и износ

    private void OnDamageChanged(Entity<GunConditionComponent> ent, ref DamageChangedEvent args)
    {
        if (args.DamageDelta == null)
            return;

        var damage = 0f;
        foreach (var amount in args.DamageDelta.DamageDict.Values)
        {
            if (amount > 0)
                damage += amount.Float();
        }

        if (damage <= 0f)
            return;

        var nextCondition = Math.Max(ent.Comp.BrokenThreshold, ent.Comp.Condition - damage);
        if (MathHelper.CloseTo(nextCondition, ent.Comp.Condition))
            return;

        ent.Comp.Condition = nextCondition;
        Gun.RefreshModifiers(ent.Owner);

        if (IsBroken(ent.Comp) && ent.Comp.JamStart > 0f && !ent.Comp.Jammed)
        {
            ent.Comp.Jammed = true;
            SetBoltForJammed(ent, true);
        }

        Dirty(ent);
    }

    private void OnTakeAmmo(Entity<GunConditionComponent> ent, ref TakeAmmoEvent args)
    {
        var multiplier = GetDamageMultiplier(ent.Comp);
        if (MathHelper.CloseTo(multiplier, 1f))
            return;

        foreach (var (ammoUid, _) in args.Ammo)
        {
            if (ammoUid is not { } uid || !_cannonBoostedQuery.TryComp(uid, out var boosted))
                continue;

            boosted.DamageMultiplier *= multiplier;
            Dirty(uid, boosted);
        }
    }

    private void OnHitscanReflectAttempt(EntityUid uid, DamageableComponent component, ref HitScanReflectAttemptEvent args)
    {
        if (args.Reflected || !_gunConditionQuery.TryComp(args.SourceItem, out var gunCondition))
        {
            _pendingHitscan = null;
            return;
        }

        var multiplier = GetDamageMultiplier(gunCondition);
        _pendingHitscan = MathHelper.CloseTo(multiplier, 1f)
            ? null
            : (uid, args.Shooter, multiplier, _timing.CurTick);
    }

    private void OnHitscanDamageModify(EntityUid uid, DamageableComponent component, DamageModifyEvent args)
    {
        if (_pendingHitscan is not var (target, shooter, multiplier, tick))
            return;

        if (_timing.CurTick != tick)
        {
            _pendingHitscan = null;
            return;
        }

        if (uid == target)
        {
            if (args.Origin == shooter)
                args.Damage *= multiplier;

            _pendingHitscan = null;
            return;
        }

        if (_bodyPartQuery.TryComp(uid, out var part) && part.Body == target)
            args.Damage *= multiplier;
    }

    private void OnAmmoShot(Entity<GunConditionComponent> ent, ref AmmoShotEvent args)
    {
        _pendingHitscan = null;

        if (args.FiredProjectiles.Count == 0)
            return;

        var multiplier = GetDamageMultiplier(ent.Comp);
        var isUnmodified = MathHelper.CloseTo(multiplier, 1f);

        foreach (var projectileUid in args.FiredProjectiles)
        {
            var hasExistingTracker = _projectileTrackerQuery.TryComp(projectileUid, out var existingTracker);
            if (isUnmodified && !hasExistingTracker)
                continue;

            if (_projectileQuery.TryComp(projectileUid, out var projectile))
            {
                var tracker = existingTracker ?? EnsureComp<GunConditionProjectileComponent>(projectileUid);
                existingTracker = tracker;
                tracker.BaseDamage ??= new DamageSpecifier(projectile.Damage);
                projectile.Damage = isUnmodified
                    ? new DamageSpecifier(tracker.BaseDamage)
                    : tracker.BaseDamage * multiplier;
                Dirty(projectileUid, projectile);
            }

            if (_staminaProjectileQuery.TryComp(projectileUid, out var stamina))
            {
                var tracker = existingTracker ?? EnsureComp<GunConditionProjectileComponent>(projectileUid);
                tracker.BaseStaminaDamage ??= stamina.Damage;
                stamina.Damage = isUnmodified
                    ? tracker.BaseStaminaDamage.Value
                    : tracker.BaseStaminaDamage.Value * multiplier;
            }
        }
    }

    private void OnGunShot(Entity<GunConditionComponent> ent, ref GunShotEvent args)
    {
        _pendingHitscan = null;

        if (IsBroken(ent.Comp))
            return;

        var wasJammed = ent.Comp.Jammed;

        // 1) Применяем износ от текущей серии выстрелов.
        var shotsFired = Math.Max(args.Ammo.Count, 1);
        var wearAmount = ent.Comp.WearPerShot * shotsFired;
        var nextCondition = Math.Max(ent.Comp.BrokenThreshold, ent.Comp.Condition - wearAmount);
        var conditionChanged = !MathHelper.CloseTo(nextCondition, ent.Comp.Condition);

        if (conditionChanged)
        {
            ent.Comp.Condition = nextCondition;
            Gun.RefreshModifiers(ent.Owner);
        }

        // 2) Если дошли до порога поломки, выходим (клиним только оружие, у которого включён клин).
        if (IsBroken(ent.Comp))
        {
            if (ent.Comp.JamStart > 0f)
            {
                ent.Comp.Jammed = true;
                if (!wasJammed)
                    SetBoltForJammed(ent.Owner, true);
            }

            Dirty(ent);
            return;
        }

        // 3) Иначе роллим клин от уже обновлённой прочности (только строго ниже JamStart).
        if (!ent.Comp.Jammed && _random.Prob(GetJamChance(ent.Comp)))
            ent.Comp.Jammed = true;

        if (!wasJammed && ent.Comp.Jammed)
            SetBoltForJammed(ent.Owner, true);

        if (conditionChanged || wasJammed != ent.Comp.Jammed)
            Dirty(ent);
    }

    #endregion

    #region Ремонт и устранение клина

    private void OnInteractUsing(Entity<GunConditionComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || ent.Comp.Condition >= ent.Comp.MaxCondition)
            return;

        if (TryStartCustomToolRepair(
                ent.Owner,
                args.User,
                args.Used,
                ent.Comp.Condition,
                ent.Comp.MaxCondition,
                ent.Comp.RepairAmount,
                new GunConditionRepairDoAfterEvent()))
        {
            args.Handled = true;
            return;
        }

        args.Handled = _tool.UseTool(
            args.Used,
            args.User,
            ent,
            ent.Comp.RepairTime,
            ent.Comp.RepairToolQuality,
            new GunConditionRepairDoAfterEvent());
    }

    private void OnRepairFinished(Entity<GunConditionComponent> ent, ref GunConditionRepairDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Used is not { } toolUid || TerminatingOrDeleted(toolUid))
            return;

        _repairToolQuery.TryComp(toolUid, out var repairTool);
        if (repairTool is { Uses: 0 })
            return;

        var amount = CalculateRepairAmount(ent.Comp.Condition, ent.Comp.MaxCondition, ent.Comp.RepairAmount, repairTool);
        if (amount <= 0f)
            return;

        args.Handled = true;

        // Уменьшаем накопленный физический урон оружия в той же пропорции, в которой устранили износ.
        if (_damageableQuery.TryComp(ent, out var damageable) && ent.Comp.MaxCondition > ent.Comp.Condition)
        {
            var fraction = amount / (ent.Comp.MaxCondition - ent.Comp.Condition);
            _damage.TryChangeDamage(ent, damageable.Damage * -fraction, ignoreResistances: true, interruptsDoAfters: false);
        }

        ent.Comp.Condition = Math.Min(ent.Comp.MaxCondition, ent.Comp.Condition + amount);
        if (ent.Comp.Jammed)
        {
            ent.Comp.Jammed = false;
            SetBoltForJammed(ent.Owner, false);
        }

        Dirty(ent);
        Gun.RefreshModifiers(ent.Owner);

        if (repairTool != null)
            ConsumeRepairTool(toolUid, repairTool);

        _popup.PopupEntity(Loc.GetString("gun-condition-repair-finished"), ent, args.User);
    }

    private void OnUnjamFinished(Entity<GunConditionComponent> ent, ref GunConditionUnjamDoAfterEvent args)
    {
        if (TryComp<GunUnjammingComponent>(args.User, out var unjamming) &&
            unjamming.DoAfter == new DoAfterId(args.User, args.DoAfter.Index))
        {
            RemComp<GunUnjammingComponent>(args.User);
        }

        if (args.Cancelled || !ent.Comp.Jammed || IsBroken(ent.Comp))
            return;

        ent.Comp.Jammed = false;
        SetBoltForJammed(ent.Owner, false);
        Dirty(ent);

        PlayUnjamSound(ent, args.User);
        _popup.PopupEntity(Loc.GetString("gun-condition-unjam-finished"), ent, args.User);
    }

    protected override void StartUnjam(Entity<GunConditionComponent> ent, EntityUid user)
    {
        var doAfter = new DoAfterArgs(EntityManager, user, ent.Comp.UnjamTime, new GunConditionUnjamDoAfterEvent(), ent, target: ent)
        {
            BreakOnDamage = true,
            BreakOnMove = false,
            NeedHand = true,
            RequireCanInteract = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfter, out var id))
            return;

        if (_doAfter.GetStatus(id) == DoAfterStatus.Running)
            EnsureComp<GunUnjammingComponent>(user).DoAfter = id;

        _popup.PopupEntity(Loc.GetString("gun-condition-unjam-started"), ent, user);
    }

    public bool TryStartCustomToolRepair(
        EntityUid target,
        EntityUid user,
        EntityUid used,
        float condition,
        float maxCondition,
        float defaultRepairAmount,
        SimpleDoAfterEvent doAfterEvent,
        string limitLocId = "gun-condition-repair-limit")
    {
        if (!_repairToolQuery.TryComp(used, out var repairTool) || repairTool.RepairFraction == null)
            return false;

        if (repairTool.Uses == 0 || CalculateRepairAmount(condition, maxCondition, defaultRepairAmount, repairTool) <= 0f)
        {
            _popup.PopupEntity(Loc.GetString(limitLocId), target, user);
            return true;
        }

        if (repairTool.RepairQuality is { } quality)
        {
            if (!_tool.UseTool(used, user, target, repairTool.RepairTime, quality, doAfterEvent, repairTool.RepairFuel) &&
                _welderQuery.TryComp(used, out var welder))
            {
                if (!_itemToggle.IsActivated(used))
                {
                    _popup.PopupEntity(Loc.GetString("welder-component-welder-not-lit-message"), used, user);
                }
                else
                {
                    var (fuel, _) = _tool.GetWelderFuelAndCapacity(used, welder);
                    if (repairTool.RepairFuel > fuel)
                        _popup.PopupEntity(Loc.GetString("welder-component-cannot-weld-message"), used, user);
                }
            }

            return true;
        }

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, repairTool.RepairTime, doAfterEvent, target, target: target, used: used)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            NeedHand = true,
            DistanceThreshold = 2f,
        });
        return true;
    }

    public bool TryResolveToolRepair(
        EntityUid toolUid,
        float condition,
        float maxCondition,
        float defaultRepairAmount,
        out float repairAmount,
        out GunConditionRepairToolComponent? repairTool)
    {
        repairAmount = 0f;
        _repairToolQuery.TryComp(toolUid, out repairTool);
        if (repairTool is { Uses: 0 })
            return false;

        repairAmount = CalculateRepairAmount(condition, maxCondition, defaultRepairAmount, repairTool);
        return repairAmount > 0f;
    }

    public static float CalculateRepairAmount(
        float condition,
        float maxCondition,
        float defaultRepairAmount,
        GunConditionRepairToolComponent? tool)
    {
        if (condition < maxCondition * Math.Clamp(tool?.RepairMinimum ?? 0f, 0f, 1f))
            return 0f;

        var limit = maxCondition * Math.Clamp(tool?.RepairLimit ?? 1f, 0f, 1f);
        var amount = tool?.RepairFraction is { } fraction ? maxCondition * fraction : defaultRepairAmount;
        return Math.Max(0f, Math.Min(amount, limit - condition));
    }

    public void ConsumeRepairTool(EntityUid toolUid, GunConditionRepairToolComponent? tool = null)
    {
        if (tool == null && !_repairToolQuery.TryComp(toolUid, out tool))
            return;

        if (tool.Uses < 0)
            return;

        tool.Uses--;
        if (tool.Uses == 0)
        {
            QueueDel(toolUid);
            return;
        }

        Dirty(toolUid, tool);
    }

    private void PlayUnjamSound(EntityUid gunUid, EntityUid user)
    {
        SoundSpecifier? sound = null;

        if (_chamberQuery.TryComp(gunUid, out var chamber))
        {
            if (chamber.BoltClosed != null)
                return;
            sound = chamber.RackSound ?? chamber.BoltClosedSound ?? chamber.BoltOpenedSound;
        }

        if (sound == null && _ballisticQuery.TryComp(gunUid, out var ballistic))
            sound = ballistic.SoundRack;

        sound ??= UnjamFallbackSound;
        _audio.PlayPredicted(sound, gunUid, user);
    }

    private void SetBoltForJammed(EntityUid gunUid, bool jammed)
    {
        if (!_chamberQuery.TryComp(gunUid, out var chamber) || chamber.BoltClosed == null)
            return;

        Gun.SetBoltClosed(gunUid, chamber, !jammed, user: null);
    }

    #endregion
}
