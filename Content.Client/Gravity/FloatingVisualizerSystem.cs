using System.Numerics;
using Content.Shared.Gravity;
using Robust.Client.GameObjects;
using Robust.Client.Animations;
using Robust.Shared.Animations;

namespace Content.Client.Gravity;

/// <inheritdoc/>
public sealed class FloatingVisualizerSystem : SharedFloatingVisualizerSystem
{
    [Dependency] private readonly AnimationPlayerSystem AnimationSystem = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<FloatingVisualsComponent, AnimationCompletedEvent>(OnAnimationCompleted);
        // #Forge-Change-Start: refresh levitation on replicated state and component removal.
        SubscribeLocalEvent<FloatingVisualsComponent, AfterAutoHandleStateEvent>(OnAfterState);
        SubscribeLocalEvent<FloatingVisualsComponent, ComponentShutdown>(OnShutdown);
        // #Forge-Change-End
    }

    /// <inheritdoc/>
    public override void FloatAnimation(EntityUid uid, Vector2 offset, string animationKey, float animationTime, bool stop = false)
    {
        // #Forge-Change-Start: preserve the resting offset and skip duplicate animations.
        if (stop)
        {
            AnimationSystem.Stop(uid, animationKey);
            // Return to the resting offset even if the animation stopped halfway through.
            if (TryComp<FloatingVisualsComponent>(uid, out var floating) && floating.RestingOffset is { } resting &&
                TryComp<SpriteComponent>(uid, out var stoppedSprite))
            {
                stoppedSprite.Offset = resting;
                floating.RestingOffset = null;
            }
            return;
        }

        // An unchanged replicated state need not allocate another animation.
        if (AnimationSystem.HasRunningAnimation(uid, animationKey))
            return;

        // Use the configured sprite offset as the start of the animation.
        var origin = Vector2.Zero;
        if (TryComp<FloatingVisualsComponent>(uid, out var visuals) && TryComp<SpriteComponent>(uid, out var sprite))
        {
            visuals.RestingOffset ??= sprite.Offset;
            origin = visuals.RestingOffset.Value;
        }
        // #Forge-Change-End

        var animation = new Animation
        {
            // We multiply by the number of extra keyframes to make time for them
            Length = TimeSpan.FromSeconds(animationTime*2),
            AnimationTracks =
            {
                new AnimationTrackComponentProperty
                {
                    ComponentType = typeof(SpriteComponent),
                    Property = nameof(SpriteComponent.Offset),
                    InterpolationMode = AnimationInterpolationMode.Linear,
                    KeyFrames =
                    {
                        // #Forge-Change-Start: animate relative to the resting offset.
                        new AnimationTrackProperty.KeyFrame(origin, 0f),
                        new AnimationTrackProperty.KeyFrame(origin + offset, animationTime),
                        new AnimationTrackProperty.KeyFrame(origin, animationTime),
                        // #Forge-Change-End
                    }
                }
            }
        };

        AnimationSystem.Play(uid, animation, animationKey); // #Forge-Change
    }

    // #Forge-Change-Start: apply animation changes received from the server.
    private void OnAfterState(Entity<FloatingVisualsComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        FloatAnimation(ent, ent.Comp.Offset, ent.Comp.AnimationKey, ent.Comp.AnimationTime, !ent.Comp.CanFloat);
    }

    private void OnShutdown(Entity<FloatingVisualsComponent> ent, ref ComponentShutdown args)
    {
        FloatAnimation(ent, ent.Comp.Offset, ent.Comp.AnimationKey, ent.Comp.AnimationTime, true);
    }
    // #Forge-Change-End

    private void OnAnimationCompleted(EntityUid uid, FloatingVisualsComponent component, AnimationCompletedEvent args)
    {
        if (args.Key != component.AnimationKey || !args.Finished) // #Forge-Change: don't restart manually stopped animations.
            return;

        FloatAnimation(uid, component.Offset, component.AnimationKey, component.AnimationTime, !component.CanFloat);
    }
}
