using Content.Shared._Forge.Condition;
using Content.Shared._Forge.Weapons.Ranged.Components;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Interaction.Events;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Content.Shared.Wieldable;
using Robust.Shared.Serialization;


namespace Content.Shared._Forge.Weapons.Ranged.Systems;


public abstract partial class SharedGunConditionSystem : EntitySystem
{
    [Dependency] protected SharedGunSystem Gun = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;

    private EntityQuery<GunComponent> _gunQuery;
    private EntityQuery<MovementSpeedModifierComponent> _speedQuery;

    public override void Initialize()
    {
        _gunQuery = GetEntityQuery<GunComponent>();
        _speedQuery = GetEntityQuery<MovementSpeedModifierComponent>();

        SubscribeLocalEvent<GunUnjammingComponent, ComponentStartup>(OnUnjammingStartup);
        SubscribeLocalEvent<GunUnjammingComponent, ComponentShutdown>(OnUnjammingShutdown);
        SubscribeLocalEvent<GunUnjammingComponent, RefreshMovementSpeedModifiersEvent>(OnUnjammingSpeed);
        SubscribeLocalEvent<GunConditionComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<GunConditionComponent, UseInHandEvent>(
            OnUseInHand,
            before: new[] { typeof(WieldableSystem), typeof(SharedGunSystem) });
        SubscribeLocalEvent<GunConditionComponent, AttemptShootEvent>(OnAttemptShoot);
        SubscribeLocalEvent<GunConditionComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<GunConditionComponent, GunRefreshModifiersEvent>(
            OnGunRefreshModifiers,
            after: new[] { typeof(WieldableSystem) });
        SubscribeLocalEvent<GunConditionComponent, GunGetAmmoSpreadEvent>(OnGetAmmoSpread);
    }

    #region События

    private void OnUnjammingStartup(Entity<GunUnjammingComponent> ent, ref ComponentStartup args)
    {
        _movement.RefreshMovementSpeedModifiers(ent);
    }

    private void OnUnjammingShutdown(Entity<GunUnjammingComponent> ent, ref ComponentShutdown args)
    {
        _movement.RefreshMovementSpeedModifiers(ent);
    }

    private void OnUnjammingSpeed(Entity<GunUnjammingComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.LifeStage >= ComponentLifeStage.Stopping ||
            !_speedQuery.TryComp(ent, out var speed) ||
            speed.BaseSprintSpeed <= 0f)
        {
            return;
        }

        args.ModifySpeed(1f, Math.Min(1f, speed.BaseWalkSpeed / speed.BaseSprintSpeed), bypassImmunity: true);
    }

    private void OnMapInit(Entity<GunConditionComponent> ent, ref MapInitEvent args)
    {
        // При 100% прочности базовый SharedGunSystem.OnMapInit уже выставил исходные статы.
        // Пересчитываем дополнительно только оружие, спавнящееся уже изношенным (например, самоделы на 80%).
        if (ent.Comp.Condition < ent.Comp.MaxCondition && _gunQuery.TryComp(ent.Owner, out var gun))
            Gun.RefreshModifiers((ent.Owner, gun));
    }

    private void OnUseInHand(Entity<GunConditionComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || !ent.Comp.Jammed || IsBroken(ent.Comp))
            return;

        // Блокируем смену хвата также на клиенте, пока сервер устраняет клин.
        args.Handled = true;
        StartUnjam(ent, args.User);
    }

    protected virtual void StartUnjam(Entity<GunConditionComponent> ent, EntityUid user)
    {
    }

    private void OnAttemptShoot(Entity<GunConditionComponent> ent, ref AttemptShootEvent args)
    {
        if (IsBroken(ent.Comp))
        {
            args.Cancelled = true;
            args.Message = Loc.GetString("gun-condition-shot-blocked-broken");
            return;
        }

        if (!ent.Comp.Jammed)
            return;

        args.Cancelled = true;
        args.Message = Loc.GetString("gun-condition-shot-blocked-jammed");
    }

    private void OnExamined(Entity<GunConditionComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var c = ent.Comp;
        using (args.PushGroup(nameof(GunConditionComponent)))
        {
            args.PushMarkup(ConditionUtility.FormatExamineStateLine(
                "gun-condition",
                c.Condition,
                c.MaxCondition,
                c.BrokenThreshold,
                c.WornThreshold,
                c.DamagedThreshold,
                c.CriticalThreshold,
                out _));
        }
    }

    private void OnGunRefreshModifiers(Entity<GunConditionComponent> ent, ref GunRefreshModifiersEvent args)
    {
        var progress = GetDegradationProgress(ent.Comp);
        if (progress <= 0f)
            return;

        var spreadMultiplier = GetSpreadMultiplier(ent.Comp, progress);
        var speedMultiplier = GetProjectileSpeedMultiplier(ent.Comp, progress);

        if (args.MinAngle.Theta > 0)
            args.MinAngle = new Angle(args.MinAngle.Theta * spreadMultiplier);

        if (args.MaxAngle.Theta > 0)
            args.MaxAngle = new Angle(args.MaxAngle.Theta * spreadMultiplier);

        if (args.AngleIncrease.Theta > 0)
            args.AngleIncrease = new Angle(args.AngleIncrease.Theta * spreadMultiplier);

        if (args.MinAngle.Theta > args.MaxAngle.Theta)
            args.MaxAngle = args.MinAngle;

        args.ProjectileSpeed *= speedMultiplier;
    }

    private void OnGetAmmoSpread(Entity<GunConditionComponent> ent, ref GunGetAmmoSpreadEvent args)
    {
        if (args.Spread.Theta <= 0)
            return;

        var progress = GetDegradationProgress(ent.Comp);
        if (progress <= 0f)
            return;

        args.Spread = new Angle(args.Spread.Theta * GetSpreadMultiplier(ent.Comp, progress));
    }

    #endregion

    #region Расчёты

    public bool IsBroken(GunConditionComponent component)
        => ConditionUtility.IsBroken(component.Condition, component.BrokenThreshold);

    public float GetJamChance(GunConditionComponent component)
    {
        var percent = ConditionUtility.GetPercent(component.Condition, component.MaxCondition);
        var (startThreshold, peakThreshold) = GetJamThresholds(component);

        // На пороге начала клинов и выше (например, при 50% и выше) клин невозможен — только строго ниже порога.
        if (startThreshold <= 0f || percent + ConditionUtility.PercentEpsilon >= startThreshold)
            return 0f;

        var minChance = Math.Clamp(component.JamChanceMin, 0f, 1f);
        var maxChance = Math.Clamp(component.JamChanceMax, 0f, 1f);

        if (percent <= peakThreshold)
            return maxChance;

        var window = startThreshold - peakThreshold;
        if (window <= 0f)
            return maxChance;

        var progress = Math.Clamp((startThreshold - percent) / window, 0f, 1f);
        var curved = MathF.Pow(progress, Math.Max(component.JamCurve, 0.01f));
        return Math.Clamp(minChance + (maxChance - minChance) * curved, 0f, 1f);
    }

    public float GetDegradationProgress(GunConditionComponent component)
        => ConditionUtility.GetDegradationProgress(
            component.Condition,
            component.MaxCondition,
            component.BrokenThreshold,
            component.DegradationStart,
            component.DegradationCurve);

    public float GetDamageMultiplier(GunConditionComponent component)
        => MathHelper.Lerp(1f, Math.Max(0f, component.MinDamageMultiplier), GetDegradationProgress(component));

    public float GetSpreadMultiplier(GunConditionComponent component)
        => GetSpreadMultiplier(component, GetDegradationProgress(component));

    public float GetProjectileSpeedMultiplier(GunConditionComponent component)
        => GetProjectileSpeedMultiplier(component, GetDegradationProgress(component));

    private static float GetSpreadMultiplier(GunConditionComponent component, float progress)
        => MathHelper.Lerp(1f, Math.Max(0f, component.MaxSpreadMultiplier), progress);

    private static float GetProjectileSpeedMultiplier(GunConditionComponent component, float progress)
        => MathHelper.Lerp(1f, Math.Max(0.05f, component.MinProjectileSpeedMultiplier), progress);

    private static (float Start, float Peak) GetJamThresholds(GunConditionComponent component)
    {
        var start = component.JamStart;
        var peak = component.JamPeak;
        return start < peak ? (peak, start) : (start, peak);
    }

    #endregion
}

[Serializable, NetSerializable]
public sealed partial class GunConditionRepairDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class GunConditionUnjamDoAfterEvent : SimpleDoAfterEvent;
