using Content.Server._Forge.Weapons.Ranged.Systems;
using Content.Server.Armor;
using Content.Server.DoAfter;
using Content.Server.Explosion.Components;
using Content.Server.Explosion.EntitySystems;
using Content.Server.Storage.EntitySystems;
using Content.Shared._Forge.Armor.Components;
using Content.Shared._Forge.Armor.Systems;
using Content.Shared.Armor;
using Content.Shared.Body.Part;
using Content.Shared.Clothing.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Explosion;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.Tools.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Timing;
using Robust.Shared.Utility;


namespace Content.Server._Forge.Armor.Systems;


public sealed partial class ArmorConditionSystem : SharedArmorConditionSystem
{
    private static readonly SoundSpecifier MaterialRepairSound = new SoundPathSpecifier("/Audio/Items/ratchet.ogg");

    /// <summary>
    ///     Внешние физические/термические/энергетические типы урона, вызывающие износ брони.
    ///     Внутренние и фоновые типы (Radiation, Asphyxiation, Bloodloss, Poison, Cellular) броню не разрушают.
    /// </summary>
    private static readonly HashSet<string> WearDamageTypes = new()
    {
        "Blunt",
        "Slash",
        "Piercing",
        "Heat",
        "Shock",
        "Caustic",
        "Cold",
        "Structural",
    };

    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private DoAfterSystem _doAfter = default!;
    [Dependency] private GunConditionSystem _gunCondition = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedToolSystem _tool = default!;

    private EntityQuery<ClothingComponent> _clothingQuery;
    private EntityQuery<ExplosionResistanceComponent> _explosionResistanceQuery;
    private EntityQuery<GodmodeComponent> _godmodeQuery;
    private EntityQuery<StackComponent> _stackQuery;
    private EntityQuery<TransformComponent> _xformQuery;

    private readonly Dictionary<EntityUid, WearHitContext> _tickHits = new();
    private GameTick _hitsTick;
    private long _nextHitId;

    public override void Initialize()
    {
        base.Initialize();

        _clothingQuery = GetEntityQuery<ClothingComponent>();
        _explosionResistanceQuery = GetEntityQuery<ExplosionResistanceComponent>();
        _godmodeQuery = GetEntityQuery<GodmodeComponent>();
        _stackQuery = GetEntityQuery<StackComponent>();
        _xformQuery = GetEntityQuery<TransformComponent>();

        SubscribeLocalEvent<ArmorConditionComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ArmorConditionComponent, InteractUsingEvent>(
            OnInteractUsing,
            before: new[] { typeof(StorageSystem), typeof(ToolRefinableSystem) });
        SubscribeLocalEvent<ArmorConditionComponent, ArmorConditionRepairDoAfterEvent>(OnToolRepairFinished);
        SubscribeLocalEvent<ArmorConditionComponent, ArmorConditionMaterialRepairDoAfterEvent>(OnMaterialRepairFinished);
        SubscribeLocalEvent<ArmorConditionComponent, BeforeExplodeEvent>(OnBeforeExplode);
        SubscribeLocalEvent<ArmorConditionComponent, ArmorExamineEvent>(
            OnArmorExamine,
            after: new[] { typeof(ExplosionSystem) });
        SubscribeLocalEvent<ArmorConditionComponent, InventoryRelayedEvent<DamageModifyEvent>>(
            OnRelayedDamageModify,
            after: new[] { typeof(ArmorSystem) });
        SubscribeLocalEvent<ArmorConditionComponent, InventoryRelayedEvent<GetExplosionResistanceEvent>>(
            OnRelayedExplosionResistance,
            after: new[] { typeof(ExplosionSystem) });
        SubscribeLocalEvent<InventoryComponent, BeforeDamageChangedEvent>(
            OnWearerBeforeDamage,
            after: new[] { typeof(SharedGodmodeSystem) });
        SubscribeLocalEvent<BodyPartComponent, BeforeDamageChangedEvent>(
            OnBodyPartBeforeDamage,
            after: new[] { typeof(SharedGodmodeSystem) });
    }

    #region Инициализация

    private void OnMapInit(Entity<ArmorConditionComponent> ent, ref MapInitEvent args)
    {
        if (!ArmorQuery.TryComp(ent.Owner, out var armor))
            return;

        EnsureBaseModifiers(ent.Comp, armor);

        // Применяем модификаторы при спавне, если действует бонус идеала или предмет заспавнен изношенным.
        if (HasIdealBonus(ent.Comp) || GetDegradationProgress(ent.Comp) > 0f || IsBroken(ent.Comp))
            RefreshArmorModifiers(ent, armor);
    }

    #endregion

    #region Износ от ударов и взрывов

    private void OnWearerBeforeDamage(EntityUid wearerUid, InventoryComponent inventory, ref BeforeDamageChangedEvent args)
    {
        EnsureCurrentTickHits();

        if (args.Cancelled || args.Damage.Empty)
        {
            _tickHits.Remove(wearerUid);
            return;
        }

        var (nonPiercing, piercing) = SplitRelevantWearDamage(args.Damage);
        if (nonPiercing <= 0f && piercing <= 0f)
        {
            _tickHits.Remove(wearerUid);
            return;
        }

        _tickHits[wearerUid] = new WearHitContext(++_nextHitId, nonPiercing, piercing);
    }

    private void OnBodyPartBeforeDamage(Entity<BodyPartComponent> partEnt, ref BeforeDamageChangedEvent args)
    {
        if (args.Cancelled || args.Damage.Empty || partEnt.Comp.Body is not { } bodyUid)
            return;

        EnsureCurrentTickHits();

        if (_tickHits.TryGetValue(bodyUid, out var ctx) && ctx.BodyEvent == null)
        {
            ctx.PendingPart = partEnt.Comp.PartType;
            ctx.HasTargetedParts = true;
            _tickHits[bodyUid] = ctx;
            return;
        }

        // Прямой урон по конечности в обход TryChangeDamage(bodyUid).
        var (nonPiercing, piercing) = SplitRelevantWearDamage(args.Damage);
        if (nonPiercing <= 0f && piercing <= 0f)
            return;

        _tickHits[bodyUid] = new WearHitContext(++_nextHitId, nonPiercing, piercing)
        {
            PendingPart = partEnt.Comp.PartType,
            HasTargetedParts = true,
        };
    }

    private void OnRelayedDamageModify(
        Entity<ArmorConditionComponent> ent,
        ref InventoryRelayedEvent<DamageModifyEvent> args)
    {
        if (_hitsTick != _timing.CurTick ||
            !_xformQuery.TryComp(ent.Owner, out var xform) ||
            !_tickHits.TryGetValue(xform.ParentUid, out var ctx))
        {
            return;
        }

        var wearerUid = xform.ParentUid;

        // Привязываем текущий экземпляр DamageModifyEvent к активной конечности на все слоты одного релея.
        if (ctx.PendingPart is { } pendingPart)
        {
            ctx.ActivePart = pendingPart;
            ctx.CurrentPartEvent = args.Args;
            ctx.PendingPart = null;
            _tickHits[wearerUid] = ctx;
        }

        var isPartRelay = ReferenceEquals(args.Args, ctx.CurrentPartEvent);
        if (isPartRelay)
        {
            if (ctx.ActivePart is { } partType && !CoversBodyPart(ent.Owner, xform, partType))
                return;
        }
        else
        {
            if (ctx.HasTargetedParts)
            {
                // Конечности Shitmed уже обработали зональный износ — общий релей тела закрывает контекст удара.
                _tickHits.Remove(wearerUid);
                return;
            }

            if (ctx.BodyEvent == null)
            {
                ctx.BodyEvent = args.Args;
                _tickHits[wearerUid] = ctx;
            }
        }

        var cond = ent.Comp;
        if (cond.LastWearHitId == ctx.HitId)
            return;

        cond.LastWearHitId = ctx.HitId;
        var effectiveDamage = ctx.NonPiercingDamage + ctx.PiercingDamage * Math.Max(0f, cond.PiercingWearMultiplier);
        ApplyWear(ent, effectiveDamage, wearerUid);
    }

    private void OnBeforeExplode(Entity<ArmorConditionComponent> ent, ref BeforeExplodeEvent args)
    {
        if (IsBroken(ent.Comp) ||
            ent.Comp.WearPerDamage <= 0f ||
            args.Damage.Empty ||
            _godmodeQuery.HasComp(ent.Owner) ||
            !_xformQuery.TryComp(ent.Owner, out var xform))
        {
            return;
        }

        EntityUid? wearerToNotify = null;
        var isWornInSlot = _inventory.TryGetContainingSlot((ent.Owner, xform, null), out var slotDef);
        if (isWornInSlot)
        {
            if ((slotDef!.SlotFlags & SlotFlags.POCKET) != SlotFlags.NONE || _godmodeQuery.HasComp(xform.ParentUid))
                return;

            wearerToNotify = xform.ParentUid;
        }

        var (nonPiercing, piercing) = SplitRelevantWearDamage(args.Damage);
        var blastDamage = nonPiercing + piercing * Math.Max(0f, ent.Comp.PiercingWearMultiplier);
        if (blastDamage <= 0f)
            return;

        // ExplosionSystem до BeforeExplodeEvent уже умножил урон на суммарный ExplosionResistance носителя (если предмет надет)
        // и на собственный ExplosionResistance самого предмета. Восстанавливаем исходную силу ударной волны по броне.
        var appliedFactor = 1f;
        if (isWornInSlot && xform.ParentUid.IsValid())
        {
            var wearerResEv = new GetExplosionResistanceEvent(args.Id);
            RaiseLocalEvent(xform.ParentUid, ref wearerResEv);
            if (wearerResEv.DamageCoefficient > 0f && wearerResEv.DamageCoefficient < 1f)
                appliedFactor *= wearerResEv.DamageCoefficient;
        }

        if (_explosionResistanceQuery.TryComp(ent.Owner, out var expRes))
        {
            var rawCoeff = GetRawExplosionCoefficient(expRes, args.Id);
            if (rawCoeff > 0f && rawCoeff < 1f)
                appliedFactor *= rawCoeff;
        }

        if (appliedFactor < 1f)
            blastDamage /= Math.Max(0.05f, appliedFactor);

        ApplyWear(ent, blastDamage, wearerToNotify);
    }

    private void ApplyWear(Entity<ArmorConditionComponent> ent, float incomingDamage, EntityUid? wearerToNotify)
    {
        var cond = ent.Comp;
        if (incomingDamage <= 0f ||
            IsBroken(cond) ||
            cond.WearPerDamage <= 0f ||
            !ArmorQuery.TryComp(ent.Owner, out var armor))
        {
            return;
        }

        var wear = incomingDamage * cond.WearPerDamage;
        var nextCondition = Math.Max(cond.BrokenThreshold, cond.Condition - wear);
        if (MathHelper.CloseTo(nextCondition, cond.Condition))
            return;

        var wasBroken = IsBroken(cond);
        cond.Condition = nextCondition;
        Dirty(ent);
        RefreshArmorModifiers(ent, armor);

        if (!wasBroken && IsBroken(cond) && wearerToNotify is { } wearerUid && wearerUid.IsValid())
        {
            _popup.PopupEntity(
                Loc.GetString("armor-condition-broken-popup"),
                wearerUid,
                wearerUid,
                PopupType.MediumCaution);
        }
    }

    #endregion

    #region Взрывозащита и детальный осмотр

    private void OnRelayedExplosionResistance(
        Entity<ArmorConditionComponent> ent,
        ref InventoryRelayedEvent<GetExplosionResistanceEvent> args)
    {
        if (!_explosionResistanceQuery.TryComp(ent.Owner, out var expRes) || !expRes.Worn)
            return;

        var rawCoeff = GetRawExplosionCoefficient(expRes, args.Args.ExplosionPrototype);
        if (rawCoeff <= 0f || rawCoeff >= 1f)
            return;

        var effectiveCoeff = GetEffectiveExplosionCoefficient(ent.Comp, rawCoeff);
        if (MathHelper.CloseTo(rawCoeff, effectiveCoeff))
            return;

        args.Args.DamageCoefficient = args.Args.DamageCoefficient / rawCoeff * effectiveCoeff;
    }

    private void OnArmorExamine(Entity<ArmorConditionComponent> ent, ref ArmorExamineEvent args)
    {
        if (!_explosionResistanceQuery.TryComp(ent.Owner, out var expRes) ||
            !expRes.Worn ||
            expRes.DamageCoefficient >= 1f)
        {
            return;
        }

        var rawValue = MathF.Round((1f - expRes.DamageCoefficient) * 100f, 1);
        var effectiveCoeff = GetEffectiveExplosionCoefficient(ent.Comp, expRes.DamageCoefficient);
        var effectiveValue = (int) MathF.Round((1f - effectiveCoeff) * 100f);
        if (MathHelper.CloseTo(rawValue, effectiveValue))
            return;

        var rawMarkup = FormattedMessage.FromMarkupPermissive(Loc.GetString(expRes.Examine, ("value", rawValue))).ToMarkup();
        var effectiveMarkup = FormattedMessage.FromMarkupPermissive(Loc.GetString(expRes.Examine, ("value", effectiveValue))).ToMarkup();

        var fullMarkup = args.Msg.ToMarkup();
        var index = fullMarkup.LastIndexOf(rawMarkup, StringComparison.Ordinal);
        if (index < 0)
            return;

        var updatedMarkup = string.Concat(
            fullMarkup.AsSpan(0, index),
            effectiveMarkup,
            fullMarkup.AsSpan(index + rawMarkup.Length));

        args.Msg.Clear();
        args.Msg.AddMarkupPermissive(updatedMarkup);
    }

    #endregion

    #region Ремонт набором, подручными инструментами и материалами

    private void OnInteractUsing(Entity<ArmorConditionComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || ent.Comp.Condition >= ent.Comp.MaxCondition || !ArmorQuery.HasComp(ent.Owner))
            return;

        // 1) Подручные ремонтные средства (изолента, чудо-клей, отвёртка, ключ, сварка и т.д.).
        if (_gunCondition.TryStartCustomToolRepair(
                ent.Owner,
                args.User,
                args.Used,
                ent.Comp.Condition,
                ent.Comp.MaxCondition,
                ent.Comp.RepairAmount,
                new ArmorConditionRepairDoAfterEvent(),
                "armor-condition-repair-limit"))
        {
            args.Handled = true;
            return;
        }

        // 2) Обслуживание универсальным набором (тем же, что и оружие).
        if (_tool.HasQuality(args.Used, ent.Comp.RepairToolQuality))
        {
            args.Handled = _tool.UseTool(
                args.Used,
                args.User,
                ent.Owner,
                ent.Comp.RepairTime,
                ent.Comp.RepairToolQuality,
                new ArmorConditionRepairDoAfterEvent());
            return;
        }

        // 3) Полевой ремонт материалами (сталь, ткань, кожа, пласталь и т.д.).
        if (!_stackQuery.TryComp(args.Used, out var stack) ||
            !ent.Comp.RepairMaterials.TryGetValue(stack.StackTypeId, out var repairEntry))
        {
            return;
        }

        if (stack.Count < repairEntry.Cost)
        {
            _popup.PopupEntity(
                Loc.GetString("armor-condition-repair-not-enough-material", ("cost", repairEntry.Cost)),
                ent.Owner,
                args.User);
            args.Handled = true;
            return;
        }

        var doAfter = new DoAfterArgs(
            EntityManager,
            args.User,
            ent.Comp.MaterialRepairTime,
            new ArmorConditionMaterialRepairDoAfterEvent(),
            ent.Owner,
            target: ent.Owner,
            used: args.Used)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            NeedHand = true,
            RequireCanInteract = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return;

        _popup.PopupEntity(Loc.GetString("armor-condition-repair-started"), ent.Owner, args.User);
        args.Handled = true;
    }

    private void OnToolRepairFinished(Entity<ArmorConditionComponent> ent, ref ArmorConditionRepairDoAfterEvent args)
    {
        if (args.Cancelled ||
            args.Handled ||
            ent.Comp.Condition >= ent.Comp.MaxCondition ||
            args.Used is not { } toolUid ||
            TerminatingOrDeleted(toolUid) ||
            !ArmorQuery.TryComp(ent.Owner, out var armor))
        {
            return;
        }

        if (!_gunCondition.TryResolveToolRepair(
                toolUid,
                ent.Comp.Condition,
                ent.Comp.MaxCondition,
                ent.Comp.RepairAmount,
                out var amount,
                out var repairTool))
        {
            return;
        }

        args.Handled = true;
        ent.Comp.Condition = Math.Min(ent.Comp.MaxCondition, ent.Comp.Condition + amount);
        Dirty(ent);
        RefreshArmorModifiers(ent, armor);

        if (repairTool != null)
            _gunCondition.ConsumeRepairTool(toolUid, repairTool);

        _popup.PopupEntity(Loc.GetString("armor-condition-repair-finished"), ent.Owner, args.User);
    }

    private void OnMaterialRepairFinished(
        Entity<ArmorConditionComponent> ent,
        ref ArmorConditionMaterialRepairDoAfterEvent args)
    {
        if (args.Cancelled ||
            ent.Comp.Condition >= ent.Comp.MaxCondition ||
            args.Used is not { } usedUid ||
            !ArmorQuery.TryComp(ent.Owner, out var armor) ||
            !_stackQuery.TryComp(usedUid, out var stack) ||
            !ent.Comp.RepairMaterials.TryGetValue(stack.StackTypeId, out var repairEntry))
        {
            return;
        }

        if (!_stack.Use(usedUid, repairEntry.Cost, stack))
        {
            _popup.PopupEntity(
                Loc.GetString("armor-condition-repair-not-enough-material", ("cost", repairEntry.Cost)),
                ent.Owner,
                args.User);
            return;
        }

        ent.Comp.Condition = Math.Min(ent.Comp.MaxCondition, ent.Comp.Condition + repairEntry.RepairAmount);
        Dirty(ent);
        RefreshArmorModifiers(ent, armor);

        _audio.PlayPvs(MaterialRepairSound, ent.Owner);
        _popup.PopupEntity(Loc.GetString("armor-condition-repair-material-finished"), ent.Owner, args.User);
    }

    #endregion

    #region Вспомогательные методы

    private void EnsureCurrentTickHits()
    {
        if (_hitsTick == _timing.CurTick)
            return;

        _tickHits.Clear();
        _hitsTick = _timing.CurTick;
    }

    private static (float NonPiercing, float Piercing) SplitRelevantWearDamage(DamageSpecifier damage)
    {
        var nonPiercing = 0f;
        var piercing = 0f;

        foreach (var (dmgType, value) in damage.DamageDict)
        {
            if (value <= 0 || !WearDamageTypes.Contains(dmgType))
                continue;

            if (dmgType == "Piercing")
                piercing += value.Float();
            else
                nonPiercing += value.Float();
        }

        return (nonPiercing, piercing);
    }

    private static float GetRawExplosionCoefficient(ExplosionResistanceComponent expRes, string explosionPrototype)
    {
        var rawCoeff = expRes.DamageCoefficient;
        IReadOnlyDictionary<string, float> protoModifiers = expRes.Modifiers;
        if (protoModifiers.TryGetValue(explosionPrototype, out var protoMod))
            rawCoeff *= protoMod;

        return rawCoeff;
    }

    private float GetEffectiveExplosionCoefficient(ArmorConditionComponent cond, float rawCoeff)
    {
        if (HasIdealBonus(cond) && cond.IdealResistanceBonus > 0f)
        {
            var minAllowed = Math.Min(rawCoeff, 0.05f);
            return MathF.Round(Math.Max(minAllowed, rawCoeff - cond.IdealResistanceBonus), 2);
        }

        return MathHelper.Lerp(1f, rawCoeff, GetProtectionMultiplier(cond));
    }

    private bool CoversBodyPart(EntityUid itemUid, TransformComponent xform, BodyPartType partType)
    {
        var coveredSlots = GetCoveredSlots(partType);

        if (_inventory.TryGetContainingSlot((itemUid, xform, null), out var slotDef))
            return (slotDef.SlotFlags & coveredSlots) != SlotFlags.NONE;

        if (!_clothingQuery.TryComp(itemUid, out var clothing) || clothing.Slots == SlotFlags.NONE)
            return true;

        return (clothing.Slots & coveredSlots) != SlotFlags.NONE;
    }

    private static SlotFlags GetCoveredSlots(BodyPartType partType) => partType switch
    {
        BodyPartType.Head => SlotFlags.HEAD | SlotFlags.MASK | SlotFlags.EYES | SlotFlags.EARS | SlotFlags.NECK,
        BodyPartType.Torso => SlotFlags.OUTERCLOTHING | SlotFlags.INNERCLOTHING | SlotFlags.BELT | SlotFlags.BACK,
        BodyPartType.Arm => SlotFlags.OUTERCLOTHING | SlotFlags.INNERCLOTHING,
        BodyPartType.Hand => SlotFlags.GLOVES,
        BodyPartType.Leg => SlotFlags.OUTERCLOTHING | SlotFlags.INNERCLOTHING | SlotFlags.LEGS,
        BodyPartType.Foot => SlotFlags.FEET,
        _ => SlotFlags.WITHOUT_POCKET,
    };

    private struct WearHitContext(long hitId, float nonPiercingDamage, float piercingDamage)
    {
        public readonly long HitId = hitId;
        public readonly float NonPiercingDamage = nonPiercingDamage;
        public readonly float PiercingDamage = piercingDamage;
        public BodyPartType? PendingPart;
        public BodyPartType? ActivePart;
        public DamageModifyEvent? CurrentPartEvent;
        public DamageModifyEvent? BodyEvent;
        public bool HasTargetedParts;
    }

    #endregion
}
