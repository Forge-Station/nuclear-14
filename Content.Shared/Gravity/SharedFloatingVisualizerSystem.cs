using System.Numerics;
using Robust.Shared.Map;
using Content.Shared.Flight.Events;

namespace Content.Shared.Gravity;

/// <summary>
/// Handles offsetting a sprite when there is no gravity
/// </summary>
// #Forge-Change: optional levitation and death handling live in a Forge partial adapter.
public abstract partial class SharedFloatingVisualizerSystem : EntitySystem
{
    [Dependency] private readonly SharedGravitySystem GravitySystem = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<FloatingVisualsComponent, ComponentStartup>(OnComponentStartup);
        SubscribeLocalEvent<GravityChangedEvent>(OnGravityChanged);
        SubscribeLocalEvent<FloatingVisualsComponent, EntParentChangedMessage>(OnEntParentChanged);
        SubscribeNetworkEvent<FlightEvent>(OnFlight);
        InitializeLevitation(); // #Forge-Change
    }

    /// <summary>
    /// Offsets a sprite with a linear interpolation animation
    /// </summary>
    public virtual void FloatAnimation(EntityUid uid, Vector2 offset, string animationKey, float animationTime, bool stop = false) { }

    // #Forge-Change-Start: use actual weightlessness and replicate only changed floating state.
    public void RefreshFloating(EntityUid uid, FloatingVisualsComponent? component = null)
    {
        if (!Resolve(uid, ref component, false))
            return;

        var transform = Transform(uid);
        var canFloat = transform.MapID != MapId.Nullspace && !IsFloatingSuppressed(uid, component) &&
            GravitySystem.IsWeightless(uid, xform: transform);
        SetFloating(uid, component, canFloat);
    }

    private void SetFloating(EntityUid uid, FloatingVisualsComponent component, bool canFloat)
    {
        if (component.CanFloat != canFloat)
        {
            component.CanFloat = canFloat;
            Dirty(uid, component);
        }

        FloatAnimation(uid, component.Offset, component.AnimationKey, component.AnimationTime, !canFloat);
    }
    // #Forge-Change-End

    private void OnComponentStartup(EntityUid uid, FloatingVisualsComponent component, ComponentStartup args)
    {
        RefreshFloating(uid, component); // #Forge-Change
    }

    private void OnGravityChanged(ref GravityChangedEvent args)
    {
        var query = EntityQueryEnumerator<FloatingVisualsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var floating, out var transform))
        {
            if (transform.MapID == MapId.Nullspace)
                continue;

            // #Forge-Change-Start: recalculate floating on map and grid gravity changes.
            if (transform.GridUid != args.ChangedGridIndex && transform.MapUid != args.ChangedGridIndex)
                continue;

            RefreshFloating(uid, floating);
            // #Forge-Change-End
        }
    }

    private void OnFlight(FlightEvent args)
    {
        var uid = GetEntity(args.Uid);
        if (!TryComp<FloatingVisualsComponent>(uid, out var floating))
            return;
        // #Forge-Change: flight packets respect the same animation state and death flag.
        SetFloating(uid, floating, !IsFloatingSuppressed(uid, floating) && args.IsFlying && args.IsAnimated);
    }

    private void OnEntParentChanged(EntityUid uid, FloatingVisualsComponent component, ref EntParentChangedMessage args)
    {
        RefreshFloating(uid, component); // #Forge-Change
    }
}
