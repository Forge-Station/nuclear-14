using Content.Server.Chat.Systems;
using Content.Shared.Damage;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Server.GameStates;

namespace Content.Server._Forge.RoundEnd;

/// <summary>
/// Adapted from Goob-Station #5077. Keep the last body and speech server-side until the scoreboard is sent.
/// </summary>
public sealed class RoundEndManifestSystem : EntitySystem
{
    [Dependency] private readonly PvsOverrideSystem _pvsOverride = default!;
    [Dependency] private readonly SharedMindSystem _minds = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MobStateComponent, MindAddedMessage>(OnMindAdded);
        SubscribeLocalEvent<MobStateComponent, EntitySpokeEvent>(OnSpoke);
    }

    private void OnMindAdded(EntityUid uid, MobStateComponent component, MindAddedMessage args)
    {
        EnsureComp<RoundEndManifestComponent>(args.Mind).LastBody = uid;
    }

    private void OnSpoke(EntityUid uid, MobStateComponent component, EntitySpokeEvent args)
    {
        if (args.Source != uid || !_minds.TryGetMind(uid, out var mindId, out _))
            return;

        if (!TryComp<RoundEndManifestComponent>(mindId, out var manifest) || manifest.LastBody != uid)
            return;

        manifest.LastWords = args.Message;
    }

    public void PopulatePlayerInfo(Entity<MindComponent> mind, ref RoundEndMessageEvent.RoundEndPlayerInfo info)
    {
        if (info.Observer || !TryComp<RoundEndManifestComponent>(mind, out var manifest))
        {
            if (TryGetEntity(mind.Comp.OriginalOwnedEntity, out var original))
                info.PlayerNetEntity = AddToManifestPvs(original.Value);

            return;
        }

        info.LastWords = manifest.LastWords;
        var body = manifest.LastBody;
        if (TerminatingOrDeleted(body) || !TryComp<MobStateComponent>(body, out var state))
        {
            info.BodyState = MobState.Invalid;
            return;
        }

        info.PlayerNetEntity = AddToManifestPvs(body);
        info.BodyState = state.CurrentState;
        if (state.CurrentState != MobState.Dead || !TryComp<DamageableComponent>(body, out var damageable))
            return;

        // DamagePerGroup is updated in place, even after the scoreboard is sent.
        foreach (var (group, damage) in damageable.DamagePerGroup)
        {
            if (damage > 0)
                (info.DamagePerGroup ??= new())[group] = damage;
        }
    }

    private NetEntity AddToManifestPvs(EntityUid body)
    {
        _pvsOverride.AddGlobalOverride(body);
        return GetNetEntity(body);
    }
}
