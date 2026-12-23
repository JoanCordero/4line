using System.Security.Cryptography;

namespace FourLine.Domain.Games.Memory;

/// <summary>
/// HU-07: reparte al azar ocho pares en la cuadricula de 4 x 4 (CA-07.1).
/// Usa un generador criptografico para que nadie pueda predecir la baraja.
/// </summary>
public static class MemoryDeck
{
    public static int[] Shuffle()
    {
        int[] cards = Enumerable.Range(1, MemoryBoard.Pairs)
            .SelectMany(value => new[] { value, value })
            .ToArray();

        RandomNumberGenerator.Shuffle(cards.AsSpan());

        return cards;
    }
}
