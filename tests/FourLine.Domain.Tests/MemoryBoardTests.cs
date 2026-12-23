using FourLine.Domain.Games.Memory;

namespace FourLine.Domain.Tests;

/// <summary>
/// HU-07. Baraja fija: las cartas 1-2, 3-4, 5-6... son pareja.
/// </summary>
public class MemoryBoardTests
{
    private static readonly int[] Fija = [1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8];

    [Fact]
    public void TableroNuevo_TieneTodasLasCartasOcultas()
    {
        var tablero = new MemoryBoard(Fija);

        Assert.All(Enumerable.Range(1, 16), carta => Assert.Null(tablero.VisibleValue(carta)));
        Assert.Equal(1, tablero.CurrentPlayer);
        Assert.Equal(0, tablero.PairsOf(1));
        Assert.Equal(0, tablero.PairsOf(2));
    }

    [Fact]
    public void Restaurar_ConDatosInconsistentesSeRechaza()
    {
        int[] sinPareja = [.. Fija[..15], 9];
        var medioPar = new int[16];
        medioPar[0] = 1;

        Assert.Throws<ArgumentException>(() => new MemoryBoard(sinPareja));
        Assert.Throws<ArgumentException>(() => new MemoryBoard(Fija, medioPar, [], 1));
        Assert.Throws<ArgumentException>(() => new MemoryBoard(Fija, new int[16], [1, 2], 1));
        Assert.Throws<ArgumentException>(() => new MemoryBoard(Fija, new int[16], [], null));
    }

    [Fact]
    public void Baraja_TieneOchoParesEnOrdenDistintoCadaVez()
    {
        var barajas = Enumerable.Range(0, 5).Select(_ => MemoryDeck.Shuffle()).ToList();

        Assert.All(barajas, cartas =>
        {
            Assert.Equal(16, cartas.Length);
            Assert.Equal(8, cartas.Distinct().Count());
            Assert.All(cartas.GroupBy(v => v), g => Assert.Equal(2, g.Count()));
        });
        Assert.True(barajas.Select(b => string.Join(",", b)).Distinct().Count() > 1);
    }
}
