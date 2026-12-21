using FourLine.Domain.Games.ConnectFour;
using Xunit;

namespace FourLine.Domain.Tests;

public class ConnectFourBoardTests
{
    [Fact]
    public void TableroInicialVacio()
    {
        var board = new ConnectFourBoard();

        for (int r = 1; r <= 6; r++)
        {
            for (int c = 1; c <= 7; c++)
            {
                Assert.Equal(0, board.GetCell(r, c));
            }
        }

        Assert.Equal(1, board.CurrentPlayer);
    }

    [Fact]
    public void FichaCaeEnFilaInferior()
    {
        var board = new ConnectFourBoard();

        bool result = board.TryPlay(1, 3, out int row);

        Assert.True(result);
        Assert.Equal(6, row);
        Assert.Equal(1, board.GetCell(6, 3));
        Assert.Equal(2, board.CurrentPlayer);
    }

    [Fact]
    public void FichasSeApilanCorrectamente()
    {
        var board = new ConnectFourBoard();

        board.TryPlay(1, 3, out _);
        board.TryPlay(2, 3, out int row);

        Assert.Equal(5, row);
        Assert.Equal(1, board.GetCell(6, 3));
        Assert.Equal(2, board.GetCell(5, 3));
    }

    [Fact]
    public void ColumnaLlenaEsRechazada()
    {
        var board = new ConnectFourBoard();

        for (int i = 0; i < 6; i++)
        {
            Assert.True(
                board.TryPlay(board.CurrentPlayer, 1, out _)
            );
        }

        int currentPlayer = board.CurrentPlayer;

        Assert.False(
            board.TryPlay(currentPlayer, 1, out _)
        );

        Assert.Equal(currentPlayer, board.CurrentPlayer);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public void ColumnaInvalidaEsRechazada(int column)
    {
        var board = new ConnectFourBoard();

        Assert.False(board.TryPlay(1, column, out _));
        Assert.Equal(1, board.CurrentPlayer);
    }

    [Fact]
    public void JugadorFueraDeTurnoEsRechazado()
    {
        var board = new ConnectFourBoard();

        Assert.False(board.TryPlay(2, 3, out _));
        Assert.Equal(0, board.GetCell(6, 3));
        Assert.Equal(1, board.CurrentPlayer);
    }

[Fact]
public void RecuperarEstadoExistente()
{
    var original = new ConnectFourBoard();

    original.TryPlay(1, 3, out _);

    var recovered = new ConnectFourBoard(
        original.GetState(),
        original.CurrentPlayer
    );

    Assert.Equal(1, recovered.GetCell(6, 3));
    Assert.Equal(2, recovered.CurrentPlayer);

    Assert.True(recovered.TryPlay(2, 3, out int row));
    Assert.Equal(5, row);
}

[Fact]
public void EstadoExportadoNoModificaTableroOriginal()
{
    var board = new ConnectFourBoard();

    int[][] state = board.GetState();

    state[5][2] = 1;

    Assert.Equal(0, board.GetCell(6, 3));
}

[Fact]
public void RechazarEstadoConFichaFlotante()
{
    var board = new ConnectFourBoard();

    int[][] state = board.GetState();

    state[0][0] = 1;

    Assert.Throws<ArgumentException>(() =>
        new ConnectFourBoard(state, 1)
    );
}

}