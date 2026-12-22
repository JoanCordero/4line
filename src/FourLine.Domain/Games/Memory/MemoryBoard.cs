namespace FourLine.Domain.Games.Memory;

public enum SelectionResult
{
    Rejected,
    FirstCard,
    Match,
    Mismatch
}

/// <summary>
/// HU-07: cuadricula de Memoria. HU-08: seleccion y comparacion de cartas.
/// HU-09: fin de la partida y ganador por cantidad de pares.
/// Las cartas se numeran de 1 a 16, de izquierda a derecha y de arriba
/// hacia abajo.
/// </summary>
public class MemoryBoard
{
    public const int Rows = 4;
    public const int Columns = 4;
    public const int Cards = Rows * Columns;
    public const int Pairs = Cards / 2;

    // Identidad de cada carta. Nunca debe salir del servidor completa.
    private readonly int[] values;

    // 0 = sin emparejar, 1 o 2 = jugador que descubrio el par.
    private readonly int[] owners;

    // Cartas descubiertas en el turno actual (cero, una o dos).
    private readonly List<int> revealed;

    public int CurrentPlayer { get; private set; }

    /// <summary>
    /// Hay dos cartas diferentes a la vista: nadie puede seleccionar
    /// hasta que se oculten con HideRevealed.
    /// </summary>
    public bool IsResolving => revealed.Count == 2;

    /// <summary>La partida termina al descubrir el ultimo par.</summary>
    public bool IsFinished => owners.All(o => o != 0);

    public int? Winner
    {
        get
        {
            if (!IsFinished || PairsOf(1) == PairsOf(2))
                return null;

            return PairsOf(1) > PairsOf(2) ? 1 : 2;
        }
    }

    public bool IsDraw => IsFinished && Winner == null;

    public MemoryBoard(int[] cards, int startingPlayer = 1)
        : this(cards, new int[Cards], [], startingPlayer)
    {
    }

    public MemoryBoard(int[] cards, int[] owners, int[] revealed, int? currentPlayer)
    {
        if (cards == null || cards.Length != Cards)
            throw new ArgumentException("Cantidad de cartas invalida");

        if (cards.GroupBy(v => v).Any(g => g.Count() != 2))
            throw new ArgumentException("Cada identidad debe aparecer dos veces");

        if (owners == null || owners.Length != Cards || owners.Any(o => o < 0 || o > 2))
            throw new ArgumentException("Pares descubiertos invalidos");

        for (int i = 0; i < Cards; i++)
        {
            if (owners[i] != owners[PairOf(cards, i)])
                throw new ArgumentException("Par incompleto");
        }

        if (revealed == null
            || revealed.Length > 2
            || revealed.Distinct().Count() != revealed.Length
            || revealed.Any(c => c < 1 || c > Cards || owners[c - 1] != 0))
        {
            throw new ArgumentException("Cartas descubiertas invalidas");
        }

        if (revealed.Length == 2 && cards[revealed[0] - 1] == cards[revealed[1] - 1])
            throw new ArgumentException("Par sin asignar");

        if (currentPlayer != null && currentPlayer != 1 && currentPlayer != 2)
            throw new ArgumentException("Jugador invalido");

        values = (int[])cards.Clone();
        this.owners = (int[])owners.Clone();
        this.revealed = [.. revealed];

        if (!IsFinished && currentPlayer == null)
            throw new ArgumentException("La partida requiere un turno");

        CurrentPlayer = currentPlayer ?? 1;
    }

    public SelectionResult TrySelect(int player, int card)
    {
        if (player != CurrentPlayer || IsResolving || IsFinished)
            return SelectionResult.Rejected;

        if (card < 1 || card > Cards)
            return SelectionResult.Rejected;

        if (owners[card - 1] != 0 || revealed.Contains(card))
            return SelectionResult.Rejected;

        revealed.Add(card);

        if (revealed.Count == 1)
            return SelectionResult.FirstCard;

        int first = revealed[0];

        if (values[first - 1] != values[card - 1])
            return SelectionResult.Mismatch;

        // Coincidencia: el par es del jugador y conserva el turno.
        owners[first - 1] = player;
        owners[card - 1] = player;
        revealed.Clear();

        return SelectionResult.Match;
    }

    /// <summary>
    /// Oculta las dos cartas diferentes y cede el turno.
    /// </summary>
    public bool HideRevealed()
    {
        if (!IsResolving)
            return false;

        revealed.Clear();
        CurrentPlayer = CurrentPlayer == 1 ? 2 : 1;

        return true;
    }

    public int PairsOf(int player) => owners.Count(o => o == player) / 2;

    public int OwnerOf(int card) => owners[card - 1];

    /// <summary>
    /// Identidad de la carta solo si los jugadores ya pueden verla.
    /// </summary>
    public int? VisibleValue(int card)
    {
        return owners[card - 1] != 0 || revealed.Contains(card)
            ? values[card - 1]
            : null;
    }

    public int[] GetCards() => (int[])values.Clone();

    public int[] GetOwners() => (int[])owners.Clone();

    public int[] GetRevealed() => [.. revealed];

    private static int PairOf(int[] cards, int index)
    {
        for (int i = 0; i < cards.Length; i++)
        {
            if (i != index && cards[i] == cards[index])
                return i;
        }

        return index;
    }
}
