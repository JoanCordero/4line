using FourLine.Domain.Games.Memory;

namespace FourLine.Domain.Tests;

/// <summary>
/// HU-08. Baraja fija: las cartas 1-2, 3-4, 5-6... son pareja.
/// </summary>
public class MemoryBoardTests
{
    private static readonly int[] Fija = [1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8];

    [Fact]
    public void Coincidencia_QuedaVisibleSumaParYConservaTurno()
    {
        var tablero = new MemoryBoard(Fija);

        Assert.Equal(SelectionResult.FirstCard, tablero.TrySelect(1, 1));
        Assert.Equal(SelectionResult.Match, tablero.TrySelect(1, 2));

        Assert.Equal(1, tablero.PairsOf(1));
        Assert.Equal(0, tablero.PairsOf(2));
        Assert.Equal(1, tablero.CurrentPlayer);
        Assert.Equal(1, tablero.VisibleValue(1));
        Assert.Equal(1, tablero.VisibleValue(2));
        Assert.False(tablero.IsResolving);
    }

    [Fact]
    public void Diferentes_SeMuestranYLuegoSeOcultanYCambiaElTurno()
    {
        var tablero = new MemoryBoard(Fija);

        tablero.TrySelect(1, 1);
        Assert.Equal(SelectionResult.Mismatch, tablero.TrySelect(1, 3));

        Assert.True(tablero.IsResolving);
        Assert.Equal(1, tablero.VisibleValue(1));
        Assert.Equal(2, tablero.VisibleValue(3));

        Assert.True(tablero.HideRevealed());

        Assert.Null(tablero.VisibleValue(1));
        Assert.Null(tablero.VisibleValue(3));
        Assert.Equal(2, tablero.CurrentPlayer);
        Assert.Equal(0, tablero.PairsOf(1));
    }

    [Fact]
    public void DuranteLaResolucion_NadiePuedeSeleccionar()
    {
        var tablero = new MemoryBoard(Fija);
        tablero.TrySelect(1, 1);
        tablero.TrySelect(1, 3);

        Assert.Equal(SelectionResult.Rejected, tablero.TrySelect(1, 5));
        Assert.Equal(SelectionResult.Rejected, tablero.TrySelect(2, 5));
    }

    [Fact]
    public void LaMismaCartaDosVeces_SeRechaza()
    {
        var tablero = new MemoryBoard(Fija);
        tablero.TrySelect(1, 1);

        Assert.Equal(SelectionResult.Rejected, tablero.TrySelect(1, 1));
        Assert.Equal([1], tablero.GetRevealed());
    }

    [Fact]
    public void CartaEmparejada_SeRechaza()
    {
        var tablero = new MemoryBoard(Fija);
        tablero.TrySelect(1, 1);
        tablero.TrySelect(1, 2);

        Assert.Equal(SelectionResult.Rejected, tablero.TrySelect(1, 1));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 0)]
    [InlineData(1, 17)]
    public void FueraDeTurnoOCartaInexistente_SeRechaza(int jugador, int carta)
    {
        var tablero = new MemoryBoard(Fija);

        Assert.Equal(SelectionResult.Rejected, tablero.TrySelect(jugador, carta));
        Assert.Empty(tablero.GetRevealed());
        Assert.Equal(1, tablero.CurrentPlayer);
    }

    [Fact]
    public void HideRevealed_SinDosCartasNoCambiaNada()
    {
        var tablero = new MemoryBoard(Fija);
        tablero.TrySelect(1, 1);

        Assert.False(tablero.HideRevealed());
        Assert.Equal(1, tablero.CurrentPlayer);
        Assert.Equal([1], tablero.GetRevealed());
    }

    [Fact]
    public void Restaurar_ConservaParesCartaVisibleYTurno()
    {
        var original = new MemoryBoard(Fija);
        original.TrySelect(1, 1);
        original.TrySelect(1, 2);
        original.TrySelect(1, 3);

        var copia = new MemoryBoard(
            original.GetCards(), original.GetOwners(), original.GetRevealed(), original.CurrentPlayer);

        Assert.Equal(1, copia.PairsOf(1));
        Assert.Equal(SelectionResult.Match, copia.TrySelect(1, 4));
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

    // ---------- HU-09: resultado ----------

    private static void DescubrirPares(MemoryBoard tablero, int jugador, int desde, int cantidad)
    {
        for (int par = desde; par < desde + cantidad; par++)
        {
            tablero.TrySelect(jugador, par * 2 - 1);
            tablero.TrySelect(jugador, par * 2);
        }
    }

    [Theory]
    [InlineData(5, 1)]
    [InlineData(3, 2)]
    [InlineData(4, null)]
    public void UltimoPar_GanaQuienTieneMasOEsEmpate(int paresJugador1, int? ganador)
    {
        var tablero = new MemoryBoard(Fija);
        DescubrirPares(tablero, 1, 1, paresJugador1);

        Assert.False(tablero.IsFinished);
        Assert.Null(tablero.Winner);
        Assert.False(tablero.IsDraw);

        // El jugador 1 falla y cede el turno.
        tablero.TrySelect(1, 13);
        tablero.TrySelect(1, 15);
        tablero.HideRevealed();
        DescubrirPares(tablero, 2, paresJugador1 + 1, 8 - paresJugador1);

        Assert.True(tablero.IsFinished);
        Assert.Equal(ganador, tablero.Winner);
        Assert.Equal(ganador is null, tablero.IsDraw);
    }

    [Fact]
    public void PartidaTerminada_NoAdmiteMasSelecciones()
    {
        var tablero = new MemoryBoard(Fija);
        DescubrirPares(tablero, 1, 1, 8);

        Assert.Equal(1, tablero.Winner);
        Assert.Equal(SelectionResult.Rejected, tablero.TrySelect(1, 1));
        Assert.Equal(SelectionResult.Rejected, tablero.TrySelect(2, 3));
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
