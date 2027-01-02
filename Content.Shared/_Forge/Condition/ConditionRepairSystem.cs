using Content.Shared._Forge.Weapons.Ranged.Components;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Popups;
using Content.Shared.Tools;
using Content.Shared.Tools.Components;
using Content.Shared.Tools.Systems;
using Robust.Shared.Prototypes;


namespace Content.Shared._Forge.Condition;


/// <summary>
///     Общая для оружия и брони логика ремонта: подручные ремонтные средства
///     (<see cref="GunConditionRepairToolComponent"/>) и расчёт восстанавливаемой прочности.
/// </summary>
public sealed partial class ConditionRepairSystem : EntitySystem
{
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private ItemToggleSystem _itemToggle = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedToolSystem _tool = default!;

    private EntityQuery<GunConditionRepairToolComponent> _repairToolQuery;
    private EntityQuery<WelderComponent> _welderQuery;

    public override void Initialize()
    {
        _repairToolQuery = GetEntityQuery<GunConditionRepairToolComponent>();
        _welderQuery = GetEntityQuery<WelderComponent>();

        SubscribeLocalEvent<GunConditionRepairToolComponent, ComponentStartup>(OnRepairToolStartup);
        SubscribeLocalEvent<GunConditionRepairToolComponent, ExaminedEvent>(OnRepairToolExamined);
    }

    #region Инструменты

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

    #region Ремонт

    /// <summary>
    ///     Подходит ли предмет для ремонта снаряжения: подручное ремонтное средство или универсальный набор обслуживания.
    /// </summary>
    public bool IsRepairTool(EntityUid used, ProtoId<ToolQualityPrototype> kitQuality)
    {
        var isCustomTool = _repairToolQuery.TryComp(used, out var tool) && tool.RepairFraction != null;
        return isCustomTool || _tool.HasQuality(used, kitQuality);
    }

    /// <summary>
    ///     Пытается начать ремонт подручным ремонтным средством.
    /// </summary>
    /// <param name="rejectedMessageId">Локаль попапа, если инструмент не подходит текущему состоянию предмета.</param>
    /// <returns>true, если предмет является подручным ремонтным средством (ремонт начат либо отклонён с попапом).</returns>
    public bool TryStartToolRepair(
        EntityUid target,
        EntityUid user,
        EntityUid used,
        float condition,
        float maxCondition,
        float defaultRepairAmount,
        SimpleDoAfterEvent doAfterEvent,
        string rejectedMessageId)
    {
        if (!_repairToolQuery.TryComp(used, out var repairTool) || repairTool.RepairFraction == null)
            return false;

        if (repairTool.Uses == 0 || CalculateRepairAmount(condition, maxCondition, defaultRepairAmount, repairTool) <= 0f)
        {
            _popup.PopupEntity(Loc.GetString(rejectedMessageId), target, user);
            return true;
        }

        if (repairTool.RepairQuality is { } quality)
        {
            if (!_tool.UseTool(used, user, target, repairTool.RepairTime, quality, doAfterEvent, repairTool.RepairFuel))
                PopupWelderProblem(used, user, repairTool.RepairFuel);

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

    /// <summary>
    ///     Серверный попап причины отказа сварки: ванильная проверка показывает его только клиенту.
    /// </summary>
    private void PopupWelderProblem(EntityUid used, EntityUid user, float requiredFuel)
    {
        if (!_welderQuery.TryComp(used, out var welder))
            return;

        if (!_itemToggle.IsActivated(used))
        {
            _popup.PopupEntity(Loc.GetString("welder-component-welder-not-lit-message"), used, user);
            return;
        }

        var (fuel, _) = _tool.GetWelderFuelAndCapacity(used, welder);
        if (requiredFuel > fuel)
            _popup.PopupEntity(Loc.GetString("welder-component-cannot-weld-message"), used, user);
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

    #endregion
}
