using System.Numerics;
using Content.Shared._Forge.Interaction;
using Content.Shared.GameTicking;
using Robust.Client.GameObjects;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Client._Forge.Interaction;

public sealed partial class InteractionAnimationSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IClientNetManager _net = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private InteractionEffectSystem _effects = default!;
    [Dependency] private SpriteSystem _sprites = default!;
    [Dependency] private TransformSystem _transform = default!;

    private static readonly EntProtoId EffectPrototype = "N14InteractionEffect";
    private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(850);
    private readonly List<Effect> _active = new();

    // Multiple clicks can share a hand, or even the same tick and sub-tick.
    // Keep predictions in input order until the matching replies arrive.
    private readonly List<Prediction> _pending = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PredictedInteractionEffect>(OnPredicted);
        SubscribeNetworkEvent<InteractionEffectEvent>(OnConfirmed);
        SubscribeNetworkEvent<InteractionEffectRejectedEvent>(OnRejected);
        SubscribeLocalEvent<LocalPlayerDetachedEvent>(_ => Clear());
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => Clear());
    }

    private void OnPredicted(PredictedInteractionEffect ev)
    {
        if (Show(ev.Effect, ev.User, ev.Target) is not { } effect)
            return;

        var deadline = _timing.RealTime + TimeSpan.FromMilliseconds(400 + 2 * (_net.ServerChannel?.Ping ?? 0));
        _pending.Add(new Prediction(ev.Effect.Id, effect, deadline));
        if (deadline > effect.PredictedUntil)
            effect.PredictedUntil = deadline;
    }

    private void OnConfirmed(InteractionEffectEvent ev)
    {
        if (ev.Pickup && _pending.Count != 0)
            CancelCompetingPickups(ev);

        if (TakePrediction(ev.Id, ev.User) is { } predicted)
        {
            // Even a replaced hand consumes its reply without taking over the newer target.
            if (predicted.Event.Pickup == ev.Pickup)
            {
                predicted.Confirmed = true;
                return;
            }

            CancelIfUnconfirmed(predicted);
        }

        if (!_effects.Enabled || !TryGetEntity(ev.User, out var user) || !TryGetEntity(ev.Target, out var target) ||
            !_effects.CanDisplay(user.Value, target.Value))
            return;

        if (Show(ev, user.Value, target.Value) is { } confirmed)
            confirmed.Confirmed = true;
    }

    private void CancelCompetingPickups(InteractionEffectEvent ev)
    {
        // Another player's pickup can arrive before our rejection. Keep the pending input for its reply.
        for (var i = _active.Count - 1; i >= 0; i--)
        {
            var other = _active[i];
            if (!other.Confirmed && other.Event.Pickup && other.Event.Target == ev.Target &&
                other.Event.User != ev.User)
                RemoveAt(i);
        }
    }

    private void OnRejected(InteractionEffectRejectedEvent ev)
    {
        if (TakePrediction(ev.Id) is { } effect)
            CancelIfUnconfirmed(effect);
    }

    private Effect? TakePrediction(InteractionEffectId id, NetEntity? user = null)
    {
        for (var i = 0; i < _pending.Count; i++)
        {
            var pending = _pending[i];
            if (pending.Id != id || user != null && pending.Effect.Event.User != user)
                continue;

            _pending.RemoveAt(i);
            return pending.Effect;
        }

        return null;
    }

    private void CancelIfUnconfirmed(Effect effect)
    {
        var index = _active.IndexOf(effect);
        if (index < 0 || effect.Confirmed)
            return;

        // Only a rejection can shorten the prediction shared by several clicks.
        effect.PredictedUntil = TimeSpan.MinValue;
        foreach (var pending in _pending)
        {
            if (pending.Effect.Uid == effect.Uid && pending.Deadline > effect.PredictedUntil)
                effect.PredictedUntil = pending.Deadline;
        }

        if (Expired(effect, _timing.RealTime))
            RemoveAt(index);
    }

    private Effect? Show(InteractionEffectEvent ev, EntityUid user, EntityUid target)
    {
        var actor = Transform(user);
        var destination = Transform(target);
        if (actor.MapID == MapId.Nullspace || actor.MapID != destination.MapID)
            return null;

        // PredictedSpawnAttachedTo is rolled back on each state update. These sprites
        // must survive until the original animation ends or its command is rejected.
        var now = _timing.RealTime;
        if (ev.Pickup)
        {
            var scale = Math.Clamp(_cfg.GetCVar(InteractionCVars.PickupScale), 0f, 1f);
            if (scale <= 0f || !float.IsFinite(scale) || !TryComp<SpriteComponent>(target, out var source))
                return null;

            var uid = SpawnAttachedTo(EffectPrototype, new EntityCoordinates(user, Vector2.Zero));
            _sprites.CopySprite((target, source), uid);
            _sprites.SetDrawDepth(uid, (int) Shared.DrawDepth.DrawDepth.Effects);
            _sprites.SetVisible(uid, true);
            return StartEffect(ev, uid, Vector2.Zero, new Vector2(0f, 0.85f), scale, now);
        }

        // A seated user and their target can have different parents on the same grid.
        if ((actor.GridUid ?? actor.MapUid) is not { } frame)
            return null;

        if (ReuseOrRemoveHand(ev, now) is { } hand)
            return hand;

        var origin = _transform.ToCoordinates(frame, _transform.GetMapCoordinates(user, actor));
        var end = _transform.ToCoordinates(frame, _transform.GetMapCoordinates(target, destination));
        return StartEffect(ev, SpawnAttachedTo(EffectPrototype, origin), origin.Position, end.Position, 1f, now);
    }

    private Effect? ReuseOrRemoveHand(InteractionEffectEvent ev, TimeSpan now)
    {
        for (var i = 0; i < _active.Count; i++)
        {
            var hand = _active[i];
            if (hand.Event.Pickup || hand.Event.User != ev.User)
                continue;

            if (hand.Event.Target == ev.Target && !Expired(hand, now))
                return hand;

            RemoveAt(i);
            break;
        }

        return null;
    }

    private Effect StartEffect(InteractionEffectEvent ev, EntityUid uid, Vector2 start, Vector2 end, float scale, TimeSpan now)
    {
        var sprite = Comp<SpriteComponent>(uid);
        sprite.NoRotation = true;
        var tilt = _random.NextAngle(Angle.FromDegrees(-40), Angle.FromDegrees(40));
        var effect = new Effect(ev, uid, start, end, sprite.Color, tilt, scale, now);
        _active.Add(effect);
        Animate(effect, 0f);
        return effect;
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var now = _timing.RealTime;
        for (var i = _active.Count - 1; i >= 0; i--)
        {
            var effect = _active[i];
            if (Expired(effect, now))
                RemoveAt(i);
            else
                Animate(effect, (float) (now - effect.Started).TotalSeconds);
        }

        // Keep timed-out commands briefly to absorb late confirmations.
        for (var i = _pending.Count - 1; i >= 0; i--)
        {
            if (now > _pending[i].Deadline + TimeSpan.FromSeconds(1))
                _pending.RemoveAt(i);
        }
    }

    private bool Expired(Effect effect, TimeSpan now)
    {
        return now - effect.Started >= Duration || Deleted(effect.Uid) ||
               !effect.Confirmed && now > effect.PredictedUntil;
    }

    // Timings from Goob #7348. The item follows the user, the hand flies to the world target.
    private void Animate(Effect effect, float age)
    {
        var move = Easings.OutBack(Math.Min(age / 0.25f, 1f));
        var grow = Easings.OutBack(Math.Min(age / 0.6f, 1f));
        var fade = Easings.InOutCirc(Math.Clamp((age - 0.6f) / 0.25f, 0f, 1f));
        var position = Vector2.Lerp(effect.Start, effect.End, move);

        if (effect.Event.Pickup)
            _sprites.SetOffset(effect.Uid, position);
        else
            _transform.SetLocalPositionNoLerp(effect.Uid, position);

        _sprites.SetRotation(effect.Uid, effect.Tilt * (1f - grow));
        _sprites.SetScale(effect.Uid, new Vector2(effect.Scale * (0.3f + 0.7f * grow)));
        _sprites.SetColor(effect.Uid, effect.Color.WithAlpha(effect.Color.A * 0.7f * (1f - fade)));
    }

    private void RemoveAt(int index)
    {
        var uid = _active[index].Uid;
        _active.RemoveAt(index);
        if (!Deleted(uid))
            Del(uid);
    }

    private void Clear()
    {
        _pending.Clear();
        for (var i = _active.Count - 1; i >= 0; i--)
            RemoveAt(i);
    }

    private readonly record struct Prediction(InteractionEffectId Id, Effect Effect, TimeSpan Deadline);

    private sealed record Effect(InteractionEffectEvent Event, EntityUid Uid, Vector2 Start, Vector2 End,
        Color Color, Angle Tilt, float Scale, TimeSpan Started)
    {
        public bool Confirmed;
        public TimeSpan PredictedUntil;
    }
}
