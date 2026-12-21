namespace FourLine.Domain.Games.ConnectFour;

public class ConnectFourBoard
{
    public const int Rows = 6;
    public const int Columns = 7;

    private readonly int[,] board = new int[Rows, Columns];

    public int CurrentPlayer { get; private set; } = 1;
    public int? Winner { get; private set; }

    public bool IsDraw => Winner == null && IsBoardFull();
    public bool IsFinished => Winner.HasValue || IsDraw;

    public ConnectFourBoard(int startingPlayer = 1)
    {
        if (startingPlayer != 1 && startingPlayer != 2)
            throw new ArgumentException("Jugador invalido");

        CurrentPlayer = startingPlayer;
    }

    public ConnectFourBoard(int[][] state, int? currentPlayer)
        : this(currentPlayer ?? 1)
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

        EvaluateRestoredBoard();

        if (!IsFinished && currentPlayer == null)
            throw new ArgumentException("La partida requiere un turno");
    }

    public int GetCell(int row, int column)
    {
        return board[row - 1, column - 1];
    }

    public int[][] GetState()
    {
        int[][] state = new int[Rows][];

        for (int r = 0; r < Rows; r++)
        {
            state[r] = new int[Columns];

            for (int c = 0; c < Columns; c++)
                state[r][c] = board[r, c];
        }

        return state;
    }

    public bool TryPlay(int player, int column, out int row)
    {
        row = 0;

        if (IsFinished)
            return false;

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

                if (HasFour(i, columnIndex, player))
                    Winner = player;

                if (!IsFinished)
                    CurrentPlayer = player == 1 ? 2 : 1;

                return true;
            }
        }

        return false;
    }

    private bool HasFour(int row, int column, int player)
    {
        return CountLine(row, column, player, 0, 1) >= 4
            || CountLine(row, column, player, 1, 0) >= 4
            || CountLine(row, column, player, 1, 1) >= 4
            || CountLine(row, column, player, 1, -1) >= 4;
    }

    private int CountLine(
        int row,
        int column,
        int player,
        int rowDirection,
        int columnDirection)
    {
        return 1
            + CountDirection(
                row, column, player,
                rowDirection, columnDirection)
            + CountDirection(
                row, column, player,
                -rowDirection, -columnDirection);
    }

    private int CountDirection(
        int row,
        int column,
        int player,
        int rowDirection,
        int columnDirection)
    {
        int count = 0;

        row += rowDirection;
        column += columnDirection;

        while (row >= 0 && row < Rows
            && column >= 0 && column < Columns
            && board[row, column] == player)
        {
            count++;

            row += rowDirection;
            column += columnDirection;
        }

        return count;
    }

    private bool IsBoardFull()
    {
        for (int c = 0; c < Columns; c++)
        {
            if (board[0, c] == 0)
                return false;
        }

        return true;
    }

    private void EvaluateRestoredBoard()
    {
        for (int r = 0; r < Rows; r++)
        {
            for (int c = 0; c < Columns; c++)
            {
                int player = board[r, c];

                if (player != 0 && HasFour(r, c, player))
                {
                    if (Winner.HasValue && Winner != player)
                        throw new ArgumentException(
                            "Estado con dos ganadores");

                    Winner = player;
                }
            }
        }
    }
}