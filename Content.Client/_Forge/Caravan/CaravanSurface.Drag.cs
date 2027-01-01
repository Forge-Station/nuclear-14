using System.Numerics;
using Content.Shared._Forge.Caravan;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using static Content.Shared._Forge.Caravan.CaravanRules;

namespace Content.Client._Forge.Caravan;

public sealed partial class CaravanSurface
{
    private int _held = -1;
    private Vector2 _press;
    private bool _dragging;
    private const float DragWidth = 88;
    private const float DragTilt = 0.075f;
    private readonly record struct DragPose(Vector2 Center, float Width, float Tilt);
    private sealed record PlayPreview(int Lane, int Target, byte Card, UIBox2 Box, float Tilt, string? Caption);
    private PlayPreview? _playPreview;
    private DragPose? _previewPose;
    private TimeSpan _dragTime;
    private DragPose AtCursor => new(CursorPosition, DragWidth, DragTilt);
    private byte ActiveCard => _dragging ? _view.Hand[_held] : Selected;
    private Color DiscardEdge => DiscardError(ActiveCard) == null ? Mint : Red;

    private sealed record Drop(Motion Motion)
    {
        public CaravanView? Result;
        public bool SyncRequested;
    }

    private Drop? _landing;
    private bool Moving => _landing != null || _flight != null;
    private bool PastDragThreshold => Vector2.DistanceSquared(_press, _pointer) >= 36 * Zoom * Zoom;

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        args.Handle();
        _pointer = args.RelativePixelPosition;
        if (Pick() is not { } hit)
            return;
        if (hit.ClosesWindow)
        {
            hit.Click?.Invoke();
            return;
        }
        if (Moving)
            return;

        _error = null;
        if (hit.Hand >= 0)
        {
            PlayCardSound(TakeSound);
            _press = _pointer;
            _held = hit.Hand;
            _previewPose = null;
            _dragTime = _time.CurTime;
            UserInterfaceManager.ControlFocused = this;
            return;
        }

        if (hit.Lane >= 0)
        {
            if (TryAim(hit) && _fast && _mode == CaravanAction.Play)
                Send(_mode);
        }
        else if (hit.ToggleMask != 0)
            Toggle(hit.ToggleMask);
        else
            hit.Click?.Invoke();
        Rebuild();
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        HideTooltip();
        _pointer = args.RelativePixelPosition;
        if (_held < 0 || _dragging || !PastDragThreshold)
            return;
        _dragging = true;
        Rebuild();
    }

    protected override void MouseExited()
    {
        base.MouseExited();
        _pointer = new Vector2(-1, -1);
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);
        if (args.Function != EngineKeyFunctions.UIClick || _held < 0)
            return;

        args.Handle();
        _pointer = args.RelativePixelPosition;
        var index = _held;
        var moved = _dragging || PastDragThreshold;
        var hit = Pick();
        StopDrag();

        if (moved && MyTurn)
            DropCard(index, hit);
        else if (hit?.Hand == index && MyTurn && !_resign)
        {
            var mode = _mode == CaravanAction.Discard ? CaravanAction.Discard : CaravanAction.Play;
            ResetChoice(_selected == index ? -1 : index, mode);
        }
        Rebuild();
    }

    private void DropCard(int index, Hit? hit)
    {
        ResetChoice(index);
        var discard = hit is { DiscardPile: true };
        if (discard && DiscardError(Selected) is { } error)
            _error = L(error);
        else if (discard || hit is { Lane: >= 0 } lane && TryAim(lane))
        {
            _mode = discard ? CaravanAction.Discard : CaravanAction.Play;
            _landing = new Drop(ReleaseMotion(0.19f));
            Send(_mode);
            return;
        }

        _selected = -1;
        _handMotions[South][index] = ReleaseMotion(0.28f);
    }

    private Motion ReleaseMotion(float duration)
    {
        var pose = _previewPose ?? AtCursor;
        return new Motion(pose.Center, _time.CurTime, duration, false, FromWidth: pose.Width, FromTilt: pose.Tilt);
    }

    private void StopDrag(bool releaseFocus = true)
    {
        _held = -1;
        _dragging = false;
        if (releaseFocus && UserInterfaceManager.ControlFocused == this)
            UserInterfaceManager.ControlFocused = null;
    }

    protected override void ControlFocusExited()
    {
        base.ControlFocusExited();
        if (_held < 0)
            return;
        StopDrag(releaseFocus: false);
        Rebuild();
    }

    private int PlayTarget(Hit hit, byte card, CaravanAction action = CaravanAction.Play)
        => Number(card) || action == CaravanAction.Disband ? Math.Max(0, _rows[hit.Lane].Last) : hit.Target;

    private PlayPreview? PreviewPlay(Hit? hit)
    {
        if (Moving || _help || _detail >= 0 || _resign || !MyTurn ||
            !_dragging && (_mode != CaravanAction.Play || Selected == None))
            return null;

        var card = ActiveCard;
        var lane = _lane;
        var target = _target;
        if (_dragging || lane < 0)
        {
            if (hit is not { Lane: >= 0 } over || over.Area && !Number(card))
                return null;
            lane = over.Lane;
            target = PlayTarget(over, card);
        }

        if (_playPreview is { } old && old.Lane == lane && old.Target == target && old.Card == card)
            return old;
        if (Check(_view.Rows, _view.Seat, CaravanAction.Play, card, lane, target, Opening) != CaravanError.None)
            return null;

        var (box, tilt) = Destination(lane, target, card);
        var caption = Number(card) ? null : Code(card) + " → " + Code(_view.Rows[lane][target]);
        return _playPreview = new PlayPreview(lane, target, card, box, tilt, caption);
    }

    // Keep the original hit boxes even when the face would spread out a crowded pile.
    private Tile PreviewGroup(Tile tile, PlayPreview play)
    {
        if (tile.Text != null)
            return tile.Lane == play.Lane ? tile with { Text = play.Caption, Tint = Oxide } : tile;

        if (RemovesGroup(play.Card, play.Lane, play.Target, tile.Lane, tile.Target))
            return tile with { Edge = Red, Tint = Color.InterpolateBetween(Color.White, Red, 0.68f) };

        return tile.Lane == play.Lane && tile.Target == play.Target && Number(tile.Card)
            ? tile with { Edge = Amber }
            : tile;
    }

    private void DrawDrag(DrawingHandleScreen handle, Hit? hit, PlayPreview? preview)
    {
        var pose = AtCursor;
        Color? edge = null;
        if (preview is { } play)
        {
            pose = new DragPose(play.Box.Center, play.Box.Width, play.Tilt);
            edge = Mint;
        }
        else if (hit is { DiscardPile: true })
            edge = DiscardEdge;
        else if (hit is { Lane: >= 0 })
            edge = Red;

        // Follow the mouse directly in free space. Ease into and out of the landing position.
        var now = _time.CurTime;
        if (_previewPose != null || preview != null)
        {
            var from = _previewPose ?? AtCursor;
            var u = 1 - MathF.Exp(-32 * (float) (now - _dragTime).TotalSeconds);
            pose = new DragPose(Vector2.Lerp(from.Center, pose.Center, u),
                MathHelper.Lerp(from.Width, pose.Width, u), MathHelper.Lerp(from.Tilt, pose.Tilt, u));
            _previewPose = preview != null || Vector2.DistanceSquared(pose.Center, AtCursor.Center) > 1 ? pose : null;
        }
        _dragTime = now;
        var box = CardBox(pose.Center, pose.Width, pose.Width * 1.4f);
        PaintCard(handle, box, ActiveCard, pose.Tilt, Color.White, edge, 1);
    }
}
