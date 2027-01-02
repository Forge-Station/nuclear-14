using Content.Shared.Damage;
using Content.Shared.Stacks;
using Content.Shared.Tools;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;


namespace Content.Shared._Forge.Armor.Components;


[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ArmorConditionComponent : Component
{
    #region Состояние

    /// <summary>
    ///     Максимальная прочность брони.
    /// </summary>
    [DataField]
    public float MaxCondition = 100f;

    /// <summary>
    ///     Текущая прочность брони.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Condition = 100f;

    /// <summary>
    ///     Порог поломки: на этом значении и ниже броня сломана и даёт 0% защиты до ремонта.
    /// </summary>
    [DataField]
    public float BrokenThreshold;

    #endregion

    #region Пороги износа

    /// <summary>
    ///     Процент прочности (и выше), при котором броня считается идеальной и даёт бонус защиты/ПУ.
    /// </summary>
    [DataField]
    public float IdealThreshold = 85f;

    /// <summary>
    ///     Порог состояния "изношенное" для отображения (строго ниже этого процента).
    /// </summary>
    [DataField]
    public float WornThreshold = 60f;

    /// <summary>
    ///     Порог состояния "повреждённое" для отображения (Examine).
    /// </summary>
    [DataField]
    public float DamagedThreshold = 35f;

    /// <summary>
    ///     Порог состояния "критическое" для отображения (Examine).
    /// </summary>
    [DataField]
    public float CriticalThreshold = 15f;

    #endregion

    #region Бонус идеального состояния

    /// <summary>
    ///     Дополнительный бонус к процентным резистам и взрывозащите в идеальном состоянии (0.04 = +4% к защите).
    /// </summary>
    [DataField]
    public float IdealResistanceBonus = 0.03f;

    /// <summary>
    ///     Дополнительный плоский порог урона (ПУ / DT) в идеальном состоянии для боевых типов урона,
    ///     от которых защищает эта броня.
    /// </summary>
    [DataField]
    public float IdealFlatReduction = 0.5f;

    #endregion

    #region Деградация защиты

    /// <summary>
    ///     Процент прочности, строго ниже которого резисты брони начинают плавно снижаться (по умолчанию с < 60%).
    /// </summary>
    [DataField]
    public float DegradationStart = 60f;

    /// <summary>
    ///     Форма падения защиты от <see cref="DegradationStart"/> до <see cref="BrokenThreshold"/>.
    ///     1.0 = линейно, >1.0 = медленнее теряет защиту в начале, <1.0 = быстрее в начале.
    /// </summary>
    [DataField]
    public float DegradationCurve = 1.35f;

    /// <summary>
    ///     Минимальная доля базовой защиты непосредственно перед поломкой (выше <see cref="BrokenThreshold"/>).
    ///     На самом пороге поломки и ниже защита всегда равна 0%.
    /// </summary>
    [DataField]
    public float MinProtectionMultiplier;

    #endregion

    #region Износ и ремонт

    /// <summary>
    ///     Потеря прочности за 1 единицу входящего внешнего физического/термического/энергетического урона.
    ///     Фоновые и внутренние типы (Radiation, Asphyxiation, Bloodloss, Poison, Cellular) броню не изнашивают.
    /// </summary>
    [DataField]
    public float WearPerDamage = 0.013f;

    /// <summary>
    ///     Дополнительный множитель износа именно от пулевого/колющего урона (Piercing).
    ///     Позволяет элитной и силовой броне гораздо лучше держать обстрел из огнестрела.
    /// </summary>
    [DataField]
    public float PiercingWearMultiplier = 1f;

    /// <summary>
    ///     Сколько прочности восстанавливается за одно обслуживание универсальным набором.
    /// </summary>
    [DataField]
    public float RepairAmount = 45f;

    /// <summary>
    ///     Время обслуживания набором (DoAfter), в секундах.
    /// </summary>
    [DataField]
    public float RepairTime = 3f;

    /// <summary>
    ///     Требуемое качество инструмента для обслуживания набором.
    /// </summary>
    [DataField]
    public ProtoId<ToolQualityPrototype> RepairToolQuality = "N14GunMaintenance";

    /// <summary>
    ///     Время ремонта обычными материалами (DoAfter), в секундах.
    /// </summary>
    [DataField]
    public float MaterialRepairTime = 3.5f;

    /// <summary>
    ///     Доступные материалы (стаки) для полевого ремонта этой брони.
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<StackPrototype>, ArmorMaterialRepairEntry> RepairMaterials = new();

    #endregion

    #region Служебное состояние (рантайм)

    /// <summary>
    ///     Исходные базовые модификаторы защиты (при 100% базовых статов прототипа).
    ///     Сохраняются автоматически на сервере при инициализации.
    /// </summary>
    [DataField]
    public DamageModifierSet? BaseModifiers;

    /// <summary>
    ///     Идентификатор последнего обработанного удара (защита от двойного списания прочности).
    /// </summary>
    [ViewVariables]
    public long LastWearHitId;

    #endregion
}

[DataDefinition, Serializable, NetSerializable]
public sealed partial class ArmorMaterialRepairEntry
{
    /// <summary>
    ///     Сколько единиц материала тратится за один ремонт.
    /// </summary>
    [DataField]
    public int Cost = 2;

    /// <summary>
    ///     Сколько прочности восстанавливает один ремонт этим материалом.
    /// </summary>
    [DataField]
    public float RepairAmount = 25f;
}
