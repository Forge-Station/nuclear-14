using Content.Shared._Forge.Weapons.Ranged.Systems;


namespace Content.Client._Forge.Weapons.Ranged.Systems;


/// <summary>
/// Клиентская реализация <see cref="SharedGunConditionSystem"/> для предикции блокировки стрельбы,
/// скорости персонажа при устранении клина, осмотра оружия и модификаторов разброса/скорости пули.
/// </summary>
public sealed partial class GunConditionPredictionSystem : SharedGunConditionSystem;