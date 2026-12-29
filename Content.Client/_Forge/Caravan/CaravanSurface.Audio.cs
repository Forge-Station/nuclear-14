using Content.Shared._Forge.Caravan;
using Robust.Client.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Player;

namespace Content.Client._Forge.Caravan;

public sealed partial class CaravanSurface
{
    [Dependency] private IEntityManager _entities = default!;

    private const string SoundRoot = "/Audio/_Forge/Effects/Caravan/";
    private static readonly SoundCollectionSpecifier TakeSound = new("N14CaravanTake");
    private static readonly SoundCollectionSpecifier PlaceSound = new("N14CaravanPlace");
    private static readonly SoundPathSpecifier DealSound = new(SoundRoot + "deal.ogg");
    private static readonly SoundPathSpecifier RevealSound = new(SoundRoot + "reveal.ogg");
    private static readonly SoundPathSpecifier DrawSound = new(SoundRoot + "draw.ogg");
    private static readonly SoundPathSpecifier DiscardSound = new(SoundRoot + "discard.ogg");
    private static readonly SoundPathSpecifier SweepSound = new(SoundRoot + "sweep.ogg");

    private void PlayCardSound(SoundSpecifier sound, float volume = -3f)
    {
        _entities.System<AudioSystem>().PlayGlobal(sound, Filter.Local(), false,
            AudioParams.Default.WithVolume(volume));
    }

    private void StartFlightSound(CaravanView move)
    {
        if (move.LastAction == CaravanAction.Discard)
            PlayCardSound(DiscardSound);
        else if (move.LastAction == CaravanAction.Play && move.LastSeat != _view.Seat)
            PlayCardSound(Opening ? RevealSound : TakeSound);
    }
}
