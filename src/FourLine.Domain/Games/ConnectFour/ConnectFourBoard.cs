namespace FourLine.Domain.Games.ConnectFour;

public class ConnectFourBoard
{
    public const int Rows = 6;
    public const int Columns = 7;

    private readonly int[,] board = new int[Rows, Columns];

    public int CurrentPlayer { get; private set; } = 1;

    public ConnectFourBoard(int startingPlayer = 1)
{
    if (startingPlayer != 1 && startingPlayer != 2)
        throw new ArgumentException("Jugador invalido");

    CurrentPlayer = startingPlayer;
}

public ConnectFourBoard(int[][] state, int currentPlayer)
    : this(currentPlayer)
{
    if (state == null || state.Length != Rows)
        throw new ArgumentException("Cantidad de filas invalida");

    for (int r = 0; r < Rows; r++)
    {
        if (state[r] == null || state[r].Length != Columns)
            throw new ArgumentException("Cantidad de columnas invalida");

        for (int c = 0; c < Columns; c++)
        {
            int value = state[r][c];

            if (value < 0 || value > 2)
                throw new ArgumentException("Ficha invalida");

            board[r, c] = value;
        }
    }

    for (int c = 0; c < Columns; c++)
    {
        bool emptyFound = false;

        for (int r = Rows - 1; r >= 0; r--)
        {
            if (board[r, c] == 0)
                emptyFound = true;
            else if (emptyFound)
                throw new ArgumentException("Ficha flotante");
        }
    }
}

public int[][] GetState()
{
    int[][] state = new int[Rows][];

    for (int r = 0; r < Rows; r++)
    {
        state[r] = new int[Columns];

        for (int c = 0; c < Columns; c++)
        {
            state[r][c] = board[r, c];
        }
    }

    return state;
}

    public int GetCell(int row, int column)
    {
        return board[row - 1, column - 1];
    }

    public bool TryPlay(int player, int column, out int row)
    {
        row = 0;

        if (player != CurrentPlayer)
            return false;

        if (column < 1 || column > Columns)
            return false;

        int columnIndex = column - 1;

        for (int i = Rows - 1; i >= 0; i--)
        {
            if (board[i, columnIndex] == 0)
            {
                board[i, columnIndex] = player;

                row = i + 1;

                CurrentPlayer = player == 1 ? 2 : 1;

                return true;
            }
        }

        return false;
    }
}