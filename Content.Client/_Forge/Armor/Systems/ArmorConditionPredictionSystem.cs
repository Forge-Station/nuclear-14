using Content.Client.Storage.Systems;
using Content.Shared._Forge.Armor.Components;
using Content.Shared._Forge.Armor.Systems;
using Content.Shared._Forge.Weapons.Ranged.Components;
using Content.Shared.Interaction;
using Content.Shared.Stacks;
using Content.Shared.Tools.Systems;


namespace Content.Client._Forge.Armor.Systems;


/// <summary>
/// Клиентская реализация <see cref="SharedArmorConditionSystem"/> для отображения состояния брони при осмотре
/// и перехвата клика ремонтными средствами до помещения предмета в карманы бронированной одежды.
/// </summary>
public sealed partial class ArmorConditionPredictionSystem : SharedArmorConditionSystem
{
    [Dependency] private SharedToolSystem _tool = default!;

    private EntityQuery<GunConditionRepairToolComponent> _repairToolQuery;
    private EntityQuery<StackComponent> _stackQuery;

    public override void Initialize()
    {
        base.Initialize();

        _repairToolQuery = GetEntityQuery<GunConditionRepairToolComponent>();
        _stackQuery = GetEntityQuery<StackComponent>();

        SubscribeLocalEvent<ArmorConditionComponent, InteractUsingEvent>(
            OnInteractUsing,
            before: new[] { typeof(StorageSystem), typeof(ToolRefinableSystem) });
    }

    private void OnInteractUsing(Entity<ArmorConditionComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || ent.Comp.Condition >= ent.Comp.MaxCondition || !ArmorQuery.HasComp(ent.Owner))
            return;

        if (_repairToolQuery.TryComp(args.Used, out var repairTool) && repairTool.RepairFraction != null)
        {
            args.Handled = true;
            return;
        }

        if (_tool.HasQuality(args.Used, ent.Comp.RepairToolQuality))
        {
            args.Handled = true;
            return;
        }

        if (_stackQuery.TryComp(args.Used, out var stack) &&
            ent.Comp.RepairMaterials.ContainsKey(stack.StackTypeId))
        {
            args.Handled = true;
        }
    }
}
