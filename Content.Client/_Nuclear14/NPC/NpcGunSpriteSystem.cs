using Content.Shared._Nuclear14.NPC;
using Robust.Client.GameObjects;
using Robust.Shared.Utility;

namespace Content.Client._Nuclear14.NPC;

/// <summary>
/// Applies <see cref="NpcGunSpriteComponent"/> as an extra sprite layer on the client.
/// </summary>
public sealed class NpcGunSpriteSystem : EntitySystem
{
    [Dependency] private readonly SpriteSystem _sprite = default!;

    private enum NpcGunSpriteKey : byte
    {
        Key
    }

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<NpcGunSpriteComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<NpcGunSpriteComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnStartup(Entity<NpcGunSpriteComponent> ent, ref ComponentStartup args)
    {
        EnsureLayer(ent);
    }

    private void OnShutdown(Entity<NpcGunSpriteComponent> ent, ref ComponentShutdown args)
    {
        if (!TryComp(ent, out SpriteComponent? sprite))
            return;

        Entity<SpriteComponent?> spriteEnt = (ent.Owner, sprite);
        if (!_sprite.LayerMapTryGet(spriteEnt, NpcGunSpriteKey.Key, out var index, false))
            return;

        _sprite.RemoveLayer(spriteEnt, index);
    }

    private void EnsureLayer(Entity<NpcGunSpriteComponent> ent)
    {
        if (!TryComp(ent, out SpriteComponent? sprite))
            return;

        if (ent.Comp.Sprite == default || string.IsNullOrWhiteSpace(ent.Comp.State))
            return;

        Entity<SpriteComponent?> spriteEnt = (ent.Owner, sprite);

        if (_sprite.LayerMapTryGet(spriteEnt, NpcGunSpriteKey.Key, out var existing, false))
            _sprite.RemoveLayer(spriteEnt, existing, logMissing: false);

        var layer = _sprite.AddLayer(spriteEnt, new SpriteSpecifier.Rsi(ent.Comp.Sprite, ent.Comp.State));
        _sprite.LayerMapSet(spriteEnt, NpcGunSpriteKey.Key, layer);
    }
}
