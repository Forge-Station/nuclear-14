using Content.Shared.Damage;
using Content.Shared.Tools;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;


namespace Content.Shared._Forge.Weapons.Ranged.Components;


[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class GunConditionComponent : Component
{
    #region Состояние

    /// <summary>
    ///     Максимальная прочность оружия.
    /// </summary>
    [DataField]
    public float MaxCondition = 100f;

    /// <summary>
    ///     Текущая прочность оружия.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Condition = 100f;

    /// <summary>
    ///     При этом значении прочности или ниже оружие сломано и не может стрелять.
    /// </summary>
    [DataField]
    public float BrokenThreshold;

    #endregion

    #region Пороги износа

    /// <summary>
    ///     Порог состояния "изношенное" для отображения (Examine).
    /// </summary>
    [DataField]
    public float WornThreshold = 70f;

    /// <summary>
    ///     Порог состояния "повреждённое" для отображения (Examine).
    /// </summary>
    [DataField]
    public float DamagedThreshold = 40f;

    /// <summary>
    ///     Порог состояния "критическое" для отображения (Examine).
    /// </summary>
    [DataField]
    public float CriticalThreshold = 15f;

    #endregion

    #region Заклинивание

    /// <summary>
    ///     Процент прочности, строго ниже которого может появляться клин.
    ///     На этом пороге и выше клин не случается.
    /// </summary>
    [DataField]
    public float JamStart = 50f;

    /// <summary>
    ///     Процент прочности, на котором шанс клина достигает <see cref="JamChanceMax"/>.
    /// </summary>
    [DataField]
    public float JamPeak = 15f;

    /// <summary>
    ///     Минимальный шанс клина (у начала зоны ниже <see cref="JamStart"/>).
    /// </summary>
    [DataField]
    public float JamChanceMin;

    /// <summary>
    ///     Максимальный шанс клина (на пороге <see cref="JamPeak"/> и ниже).
    /// </summary>
    [DataField]
    public float JamChanceMax = 0.30f;

    /// <summary>
    ///     Форма роста шанса клина между <see cref="JamStart"/> и <see cref="JamPeak"/>.
    ///     1.0 = линейно, >1.0 = растёт медленнее в начале, <1.0 = быстрее в начале.
    /// </summary>
    [DataField]
    public float JamCurve = 1f;

    /// <summary>
    ///     Флаг активного клина: если true, оружие не стреляет до устранения.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Jammed;

    #endregion

    #region Деградация характеристик

    /// <summary>
    ///     Процент прочности, ниже которого начинают нарастать штрафы к урону, разбросу и скорости пули.
    ///     При 100 штрафы плавно растут от полной прочности до <see cref="BrokenThreshold"/>.
    /// </summary>
    [DataField]
    public float DegradationStart = 100f;

    /// <summary>
    ///     Форма роста штрафов к характеристикам от <see cref="DegradationStart"/> до <see cref="BrokenThreshold"/>.
    ///     1.0 = линейно, >1.0 = медленнее в начале, <1.0 = быстрее в начале.
    /// </summary>
    [DataField]
    public float DegradationCurve = 1f;

    /// <summary>
    ///     Минимальный множитель урона на пороге поломки (0.70 = снижение урона максимум на 30%).
    /// </summary>
    [DataField]
    public float MinDamageMultiplier = 0.70f;

    /// <summary>
    ///     Максимальный множитель разброса на пороге поломки (1.60 = увеличение разброса максимум на 60%).
    /// </summary>
    [DataField]
    public float MaxSpreadMultiplier = 1.60f;

    /// <summary>
    ///     Минимальный множитель скорости пули на пороге поломки (0.75 = снижение скорости пули максимум на 25%).
    /// </summary>
    [DataField]
    public float MinProjectileSpeedMultiplier = 0.75f;

    #endregion

    #region Износ и ремонт

    /// <summary>
    ///     Потеря прочности за один выстрел.
    /// </summary>
    [DataField]
    public float WearPerShot = 0.45f;

    /// <summary>
    ///     Сколько прочности восстанавливается за одно обслуживание.
    /// </summary>
    [DataField]
    public float RepairAmount = 35f;

    /// <summary>
    ///     Время обслуживания оружия (DoAfter), в секундах.
    /// </summary>
    [DataField]
    public float RepairTime = 2.5f;

    /// <summary>
    ///     Время устранения клина пустой рукой (DoAfter), в секундах.
    /// </summary>
    [DataField]
    public float UnjamTime = 1.25f;

    /// <summary>
    ///     Требуемое качество инструмента для обслуживания оружия.
    /// </summary>
    [DataField]
    public ProtoId<ToolQualityPrototype> RepairToolQuality = "N14GunMaintenance";

    #endregion
}

[RegisterComponent]
public sealed partial class GunConditionRepairToolComponent : Component
{
    /// <summary>
    ///     Сколько успешных обслуживаний может выполнить инструмент.
    ///     -1 означает бесконечное число использований.
    /// </summary>
    [DataField]
    public int Uses = 1;

    /// <summary>Доля максимальной прочности за ремонт; null использует штатный ремкомплект.</summary>
    [DataField]
    public float? RepairFraction;

    /// <summary>Максимальная доля прочности, доступная этому инструменту.</summary>
    [DataField]
    public float RepairLimit = 1f;

    /// <summary>Минимальная доля прочности для начала ремонта этим инструментом.</summary>
    [DataField]
    public float RepairMinimum;

    [DataField]
    public ProtoId<ToolQualityPrototype>? RepairQuality;

    [DataField]
    public float RepairFuel;

    [DataField]
    public float RepairTime = 4f;
}

/// <summary>
///     Хранит исходный базовый урон снаряда до применения штрафа от состояния оружия,
///     чтобы повторный выстрел одним и тем же снарядом не умножал штраф повторно.
/// </summary>
[RegisterComponent]
public sealed partial class GunConditionProjectileComponent : Component
{
    [DataField]
    public DamageSpecifier? BaseDamage;

    [DataField]
    public float? BaseStaminaDamage;
}
