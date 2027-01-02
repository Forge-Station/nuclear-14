using Content.Shared._Forge.Armor.Components;
using Content.Shared._Forge.Condition;
using Content.Shared.Armor;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Stacks;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Tools.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;


namespace Content.Shared._Forge.Armor.Systems;


public abstract partial class SharedArmorConditionSystem : EntitySystem
{
    /// <summary>
    ///     Боевые типы прямого удара/выстрела, на которые распространяется плоский порог урона (ПУ / DT) идеальной брони.
    ///     Фоновые типы вроде Radiation исключены, чтобы плоский срез не занулял мелкие тики радиации.
    /// </summary>
    private static readonly HashSet<string> IdealFlatDamageTypes = new()
    {
        "Blunt",
        "Slash",
        "Piercing",
        "Heat",
        "Shock",
    };

    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ConditionRepairSystem _repair = default!;

    protected EntityQuery<ArmorComponent> ArmorQuery;
    protected EntityQuery<StackComponent> StackQuery;

    public override void Initialize()
    {
        ArmorQuery = GetEntityQuery<ArmorComponent>();
        StackQuery = GetEntityQuery<StackComponent>();

        SubscribeLocalEvent<ArmorConditionComponent, ExaminedEvent>(OnExamined);

        // Ремонт должен срабатывать раньше карманов бронированной одежды и разборки ломом.
        SubscribeLocalEvent<ArmorConditionComponent, InteractUsingEvent>(
            OnInteractUsing,
            before: new[] { typeof(SharedStorageSystem), typeof(ToolRefinableSystem) });
    }

    #region События

    private void OnInteractUsing(Entity<ArmorConditionComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled ||
            ent.Comp.Condition >= ent.Comp.MaxCondition ||
            !ArmorQuery.HasComp(ent.Owner) ||
            !CanRepairWith(ent.Comp, args.Used))
        {
            return;
        }

        args.Handled = TryStartRepair(ent, args.User, args.Used);
    }

    /// <summary>
    ///     Чем можно чинить эту броню: подручные средства, универсальный набор или материалы из <c>RepairMaterials</c>.
    /// </summary>
    private bool CanRepairWith(ArmorConditionComponent cond, EntityUid used)
    {
        return _repair.IsRepairTool(used, cond.RepairToolQuality) ||
               StackQuery.TryComp(used, out var stack) && cond.RepairMaterials.ContainsKey(stack.StackTypeId);
    }

    /// <summary>
    ///     Начинает ремонт. На клиенте лишь предсказывает перехват клика, сам ремонт делает сервер.
    /// </summary>
    protected virtual bool TryStartRepair(Entity<ArmorConditionComponent> ent, EntityUid user, EntityUid used)
    {
        return true;
    }

    private void OnExamined(Entity<ArmorConditionComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || !ArmorQuery.HasComp(ent.Owner))
            return;

        var c = ent.Comp;
        var idealThreshold = c.IdealResistanceBonus > 0f || c.IdealFlatReduction > 0f
            ? c.IdealThreshold
            : float.PositiveInfinity;

        using (args.PushGroup(nameof(ArmorConditionComponent)))
        {
            args.PushMarkup(ConditionUtility.FormatExamineStateLine(
                "armor-condition",
                c.Condition,
                c.MaxCondition,
                c.BrokenThreshold,
                c.WornThreshold,
                c.DamagedThreshold,
                c.CriticalThreshold,
                out var state,
                idealThreshold));

            if (state == ConditionState.Ideal)
                args.PushMarkup(Loc.GetString("armor-condition-examine-ideal"));
            else if (state == ConditionState.Broken)
                args.PushMarkup(Loc.GetString("armor-condition-examine-broken"));

            if (c.Condition < c.MaxCondition && FormatRepairMaterials(c.RepairMaterials) is { } repairLine)
                args.PushMarkup(repairLine);
        }
    }

    private string? FormatRepairMaterials(Dictionary<ProtoId<StackPrototype>, ArmorMaterialRepairEntry> materials)
    {
        if (materials.Count == 0)
            return null;

        var parts = new List<string>(materials.Count);
        foreach (var (stackId, entry) in materials)
        {
            var name = stackId.Id;
            if (_proto.TryIndex(stackId, out var stackProto))
            {
                if (_proto.TryIndex<EntityPrototype>(stackProto.Spawn, out var entProto) &&
                    !string.IsNullOrWhiteSpace(entProto.Name))
                {
                    name = entProto.Name;
                }
                else if (!string.IsNullOrWhiteSpace(stackProto.Name))
                {
                    name = Loc.GetString(stackProto.Name);
                }
            }

            parts.Add($"{name} (×{entry.Cost})");
        }

        return Loc.GetString("armor-condition-examine-repair", ("materials", string.Join(", ", parts)));
    }

    #endregion

    #region Расчёты и обновление защиты

    protected void EnsureBaseModifiers(ArmorConditionComponent component, ArmorComponent armor)
    {
        if (component.BaseModifiers != null)
            return;

        component.BaseModifiers = new DamageModifierSet
        {
            Coefficients = new Dictionary<string, float>(armor.Modifiers.Coefficients),
            FlatReduction = new Dictionary<string, float>(armor.Modifiers.FlatReduction),
        };
    }

    public void RefreshArmorModifiers(Entity<ArmorConditionComponent> ent, ArmorComponent? armor = null)
    {
        if (armor == null && !ArmorQuery.TryComp(ent.Owner, out armor))
            return;

        var cond = ent.Comp;
        EnsureBaseModifiers(cond, armor);

        var baseModifiers = cond.BaseModifiers!;
        var current = armor.Modifiers;
        var isIdeal = HasIdealBonus(cond);
        var protection = GetProtectionMultiplier(cond);

        var updated = new DamageModifierSet();
        var changed = false;

        foreach (var (type, baseCoeff) in baseModifiers.Coefficients)
        {
            float nextCoeff;
            if (baseCoeff >= 1f)
            {
                // Уязвимости (coeff >= 1) не ослабляем и не усиливаем.
                nextCoeff = baseCoeff;
            }
            else if (isIdeal && cond.IdealResistanceBonus > 0f)
            {
                // В идеальном состоянии усиливаем защиту, не доводя неиммунную броню до 100% иммунитета.
                var minAllowed = Math.Min(baseCoeff, 0.05f);
                nextCoeff = MathF.Round(Math.Max(minAllowed, baseCoeff - cond.IdealResistanceBonus), 2);
            }
            else
            {
                // С шагом 1% (2 знака), чтобы в осмотре всегда были ровные целые проценты без хвостов float.
                nextCoeff = MathF.Round(MathHelper.Lerp(1f, baseCoeff, protection), 2);
            }

            updated.Coefficients[type] = nextCoeff;
            if (!current.Coefficients.TryGetValue(type, out var curCoeff) || !MathHelper.CloseTo(curCoeff, nextCoeff))
                changed = true;
        }

        if (current.Coefficients.Count != updated.Coefficients.Count)
            changed = true;

        foreach (var (type, baseFlat) in baseModifiers.FlatReduction)
        {
            if (baseFlat <= 0f)
            {
                updated.FlatReduction[type] = baseFlat;
                continue;
            }

            var scaledFlat = QuantizeQuarter(baseFlat * protection);
            if (scaledFlat > 0f)
                updated.FlatReduction[type] = scaledFlat;
        }

        if (isIdeal && cond.IdealFlatReduction > 0f)
        {
            var bonusFlat = QuantizeQuarter(cond.IdealFlatReduction);
            if (bonusFlat > 0f)
            {
                foreach (var (type, baseCoeff) in baseModifiers.Coefficients)
                {
                    if (baseCoeff >= 1f || !IdealFlatDamageTypes.Contains(type))
                        continue;

                    updated.FlatReduction.TryGetValue(type, out var existingFlat);
                    updated.FlatReduction[type] = QuantizeQuarter(existingFlat + bonusFlat);
                }
            }
        }

        if (current.FlatReduction.Count != updated.FlatReduction.Count)
        {
            changed = true;
        }
        else
        {
            foreach (var (type, nextFlat) in updated.FlatReduction)
            {
                if (!current.FlatReduction.TryGetValue(type, out var curFlat) || !MathHelper.CloseTo(curFlat, nextFlat))
                {
                    changed = true;
                    break;
                }
            }
        }

        if (!changed)
            return;

        armor.Modifiers = updated;
        Dirty(ent.Owner, armor);
    }

    public bool IsBroken(ArmorConditionComponent component)
        => ConditionUtility.IsBroken(component.Condition, component.BrokenThreshold);

    public bool HasIdealBonus(ArmorConditionComponent component)
        => !IsBroken(component) &&
           (component.IdealResistanceBonus > 0f || component.IdealFlatReduction > 0f) &&
           ConditionUtility.IsIdeal(component.Condition, component.MaxCondition, component.IdealThreshold);

    public float GetDegradationProgress(ArmorConditionComponent component)
        => ConditionUtility.GetDegradationProgress(
            component.Condition,
            component.MaxCondition,
            component.BrokenThreshold,
            component.DegradationStart,
            component.DegradationCurve);

    public float GetProtectionMultiplier(ArmorConditionComponent component)
    {
        if (IsBroken(component))
            return 0f;

        var progress = GetDegradationProgress(component);
        var minProtection = Math.Clamp(component.MinProtectionMultiplier, 0f, 1f);
        return MathHelper.Lerp(1f, minProtection, progress);
    }

    private static float QuantizeQuarter(float value)
        => MathF.Round(value * 4f) / 4f;

    #endregion
}

[Serializable, NetSerializable]
public sealed partial class ArmorConditionRepairDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class ArmorConditionMaterialRepairDoAfterEvent : SimpleDoAfterEvent;
