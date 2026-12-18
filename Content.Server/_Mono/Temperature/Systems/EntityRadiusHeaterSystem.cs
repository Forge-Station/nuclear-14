using Content.Server._Mono.Temperature.Components;

namespace Content.Server._Mono.Temperature.Systems;

/// <summary>N14 stub: always treat heaters as active; full Mono heat transfer omitted.</summary>
public sealed partial class EntityRadiusHeaterSystem : EntitySystem
{
    public const float MaxRadius = 5f;

    public bool IsActive(EntityUid uid, EntityRadiusHeaterComponent comp) => true;
}
