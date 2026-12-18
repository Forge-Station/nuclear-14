using Content.Shared._Forge.CombatModeVisuals;
using Content.Shared.CombatMode;
// #Forge-Change-Start
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
// #Forge-Change-End
using Robust.Client.GameObjects;

namespace Content.Client._Forge.CombatModeVisuals;

public sealed class CombatModeVisualsSystem : EntitySystem
{
    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<CombatModeVisualsComponent, CombatModeComponent, SpriteComponent>();
        // #Forge-Change-Start: hide combat layers while a mob is incapacitated.
        while (query.MoveNext(out var uid, out var visuals, out var combat, out var sprite))
        {
            var visible = combat.IsInCombatMode &&
                (!TryComp<MobStateComponent>(uid, out var mobState) || mobState.CurrentState == MobState.Alive);
            if (visuals.LastInCombat == visible)
                continue;

            visuals.LastInCombat = visible;
            foreach (var key in visuals.Layers)
            {
                if (sprite.LayerMapTryGet(key, out var layer))
                    sprite.LayerSetVisible(layer, visible);
            }
        }
        // #Forge-Change-End
    }
}
