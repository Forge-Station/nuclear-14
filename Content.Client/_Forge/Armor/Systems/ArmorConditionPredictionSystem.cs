using Content.Shared._Forge.Armor.Systems;


namespace Content.Client._Forge.Armor.Systems;


/// <summary>
/// Клиентская реализация <see cref="SharedArmorConditionSystem"/>: осмотр состояния брони
/// и предсказание перехвата клика ремонтными средствами (см. <c>TryStartRepair</c> в базовой системе).
/// </summary>
public sealed class ArmorConditionPredictionSystem : SharedArmorConditionSystem;
