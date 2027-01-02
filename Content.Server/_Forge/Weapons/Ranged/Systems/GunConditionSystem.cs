using Content.Server._Forge.Structures.BallisticCover;
using Content.Server.Body.Systems;
using Content.Server.DoAfter;
using Content.Server.Inventory;
using Content.Server.Silicons.Borgs;
using Content.Server.Storage.EntitySystems;
using Content.Shared._Forge.Condition;
using Content.Shared._Forge.Weapons.Ranged.Components;
using Content.Shared._Forge.Weapons.Ranged.Systems;
using Content.Shared.Body.Part;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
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
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private ConditionRepairSystem _repair = default!;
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
        _chamberQuery = GetEntityQuery<ChamberMagazineAmmoProviderComponent>();
        _ballisticQuery = GetEntityQuery<BallisticAmmoProviderComponent>();
        _cannonBoostedQuery = GetEntityQuery<CannonBoostedComponent>();

        SubscribeLocalEvent<GunComponent, ComponentStartup>(OnGunStartup);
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

    #region Инициализация

    private void OnGunStartup(EntityUid uid, GunComponent component, ref ComponentStartup args)
    {
        if (!_itemQuery.HasComp(uid) || _gunConditionQuery.HasComp(uid))
            return;

        EnsureComp<GunConditionComponent>(uid);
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

        if (_repair.TryStartToolRepair(
                ent.Owner,
                args.User,
                args.Used,
                ent.Comp.Condition,
                ent.Comp.MaxCondition,
                ent.Comp.RepairAmount,
                new GunConditionRepairDoAfterEvent(),
                "gun-condition-repair-limit"))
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

        var amount = ConditionRepairSystem.CalculateRepairAmount(ent.Comp.Condition, ent.Comp.MaxCondition, ent.Comp.RepairAmount, repairTool);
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
            _repair.ConsumeRepairTool(toolUid, repairTool);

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
