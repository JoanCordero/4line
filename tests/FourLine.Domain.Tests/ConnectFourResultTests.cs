using FourLine.Domain.Games.ConnectFour;
using Xunit;

namespace FourLine.Domain.Tests;

public class ConnectFourResultTests
{
    private ConnectFourBoard PlaySequence(params int[] columns)
    {
        var board = new ConnectFourBoard();

        foreach (int column in columns)
        {
            Assert.False(board.IsFinished);

            Assert.True(
                board.TryPlay(board.CurrentPlayer, column, out _)
            );
        }

        return board;
    }

    [Fact]
    public void VictoriaHorizontal()
    {
        var board = PlaySequence(1, 1, 2, 2, 3, 3, 4);

        Assert.Equal(1, board.Winner);
        Assert.True(board.IsFinished);
        Assert.False(board.IsDraw);
    }

    [Fact]
    public void VictoriaVertical()
    {
        var board = PlaySequence(1, 2, 1, 2, 1, 2, 1);

        Assert.Equal(1, board.Winner);
        Assert.True(board.IsFinished);
    }

    [Fact]
    public void VictoriaDiagonalAscendente()
    {
        var board = PlaySequence(
            1, 2, 2, 3, 7, 3, 3, 4, 7, 4, 6, 4, 4
        );

        Assert.Equal(1, board.Winner);
    }

    [Fact]
    public void VictoriaDiagonalDescendente()
    {
        var board = PlaySequence(
            7, 6, 6, 5, 1, 5, 5, 4, 1, 4, 2, 4, 4
        );

        Assert.Equal(1, board.Winner);
    }

    [Fact]
    public void VictoriaJugadorDos()
    {
        var board = PlaySequence(2, 1, 2, 1, 3, 1, 3, 1);

        Assert.Equal(2, board.Winner);
    }

    [Fact]
    public void RechazarJugadasDespuesDeVictoria()
    {
        var board = PlaySequence(1, 2, 1, 2, 1, 2, 1);

        Assert.False(
            board.TryPlay(board.CurrentPlayer, 3, out _)
        );

        Assert.Equal(0, board.GetCell(6, 3));
    }

    [Fact]
    public void TableroCompletoSinGanadorEsEmpate()
    {
        var board = PlaySequence(
            2, 5, 2, 7, 7, 1, 2, 2, 4, 4,
            5, 7, 7, 4, 2, 7, 2, 6, 3, 4,
            6, 3, 3, 6, 3, 3, 4, 7, 4, 3,
            5, 5, 5, 5, 6, 1, 6, 6, 1, 1,
            1, 1
        );

        Assert.True(board.IsDraw);
        Assert.True(board.IsFinished);
        Assert.Null(board.Winner);
    }

    [Fact]
    public void VictoriaTienePrioridadSobreEmpate()
    {
        var board = PlaySequence(
            7, 2, 4, 4, 2, 3, 5, 3, 7, 2,
            3, 3, 2, 5, 4, 6, 6, 4, 2, 2,
            7, 6, 5, 4, 6, 4, 3, 5, 1, 5,
            3, 6, 6, 7, 1, 1, 7, 1, 5, 1,
            7, 1
        );

        Assert.Equal(2, board.Winner);
        Assert.False(board.IsDraw);
        Assert.True(board.IsFinished);
    }

    [Fact]
    public void RecuperarPartidaFinalizada()
    {
        var original = PlaySequence(1, 2, 1, 2, 1, 2, 1);

        var recovered = new ConnectFourBoard(
            original.GetState(), null
        );

        Assert.Equal(1, recovered.Winner);
        Assert.True(recovered.IsFinished);

        Assert.False(
            recovered.TryPlay(recovered.CurrentPlayer, 3, out _)
        );
    }
}