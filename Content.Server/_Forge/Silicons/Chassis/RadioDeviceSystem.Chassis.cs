using Content.Server.Radio.Components;

namespace Content.Server.Radio.EntitySystems;

public sealed partial class RadioDeviceSystem
{
    public void CopyChassisRadioSettings(EntityUid source, EntityUid target)
    {
        if (TryComp<RadioMicrophoneComponent>(source, out var sourceMicrophone) &&
            TryComp<RadioMicrophoneComponent>(target, out var targetMicrophone))
        {
            targetMicrophone.Frequency = sourceMicrophone.Frequency;
            SetMicrophoneEnabled(target, null, sourceMicrophone.Enabled, quiet: true, component: targetMicrophone);
            UpdateHandheldRadioUi((target, targetMicrophone));
        }
        if (TryComp<RadioSpeakerComponent>(source, out var sourceSpeaker))
            SetSpeakerEnabled(target, null, sourceSpeaker.Enabled, quiet: true);
    }
}
