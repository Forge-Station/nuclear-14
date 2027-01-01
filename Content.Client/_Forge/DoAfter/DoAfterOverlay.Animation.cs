namespace Content.Client.DoAfter;

public sealed partial class DoAfterOverlay
{
    // Ephemeral Space #2195, Goob #7348 / #7350. Keep Forge's two HUD styles and cancellation flash.
    internal static float GetBarAlpha(TimeSpan age, TimeSpan delay, bool cancelled)
    {
        var elapsed = (float) age.TotalSeconds;
        if (cancelled)
            return Math.Clamp(elapsed / 0.3f, 0f, 1f);

        // A short action fades from the opacity it actually reached.
        var duration = (float) delay.TotalSeconds;
        var fadeIn = Math.Clamp(Math.Min(elapsed, duration) / 0.3f, 0f, 1f);
        return fadeIn * Math.Clamp(1f - (elapsed - duration) / 0.2f, 0f, 1f);
    }

    internal static float GetBarOffset(TimeSpan age, float height)
    {
        var top = height / 2f + 0.05f;
        var progress = Math.Clamp((float) age.TotalSeconds / 0.5f, 0f, 1f);
        return MathHelper.Lerp(top / 6f, top, Easings.OutSine(progress));
    }
}
