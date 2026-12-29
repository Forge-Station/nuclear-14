using System.IO;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Forge.Caravan;

[Prototype]
public sealed partial class CaravanDeckPrototype : IPrototype, ISerializationHooks
{
    public static readonly ProtoId<CaravanDeckPrototype> Standard = "N14CaravanStandard";
    public static readonly ProtoId<CaravanDeckPrototype> Trader = "N14CaravanTrader";
    public static readonly ProtoId<CaravanDeckPrototype> Saboteur = "N14CaravanSaboteur";

    [IdDataField] public string ID { get; private set; } = default!;
    [DataField("spades")] private string[] _spades = [];
    [DataField("hearts")] private string[] _hearts = [];
    [DataField("clubs")] private string[] _clubs = [];
    [DataField("diamonds")] private string[] _diamonds = [];
    [DataField("joker")] private bool _joker;

    public ulong Mask { get; private set; }

    void ISerializationHooks.AfterDeserialization()
    {
        var mask = _joker ? 1UL << CaravanRules.Joker : 0UL;
        AddSuit(_spades, 0);
        AddSuit(_hearts, 1);
        AddSuit(_clubs, 2);
        AddSuit(_diamonds, 3);
        if (!CaravanRules.ValidDeck(mask))
            throw new InvalidDataException($"{ID} needs at least {CaravanRules.Minimum} cards.");
        Mask = mask;

        void AddSuit(string[] ranks, int suit)
        {
            foreach (var rank in ranks)
            {
                var index = Array.IndexOf(CaravanRules.Ranks, rank);
                if (index < 0)
                    throw new InvalidDataException($"Unknown rank '{rank}' in {ID}.");

                var card = 1UL << (suit * CaravanRules.Ranks.Length + index);
                if ((mask & card) != 0)
                    throw new InvalidDataException($"Duplicate rank '{rank}' in suit {suit} of {ID}.");
                mask |= card;
            }
        }
    }
}
