namespace FourLine.Domain.Games.Memory;

/// <summary>
/// HU-07: cuadricula de Memoria. La seleccion de cartas se agrega con HU-08.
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

    public bool AllMatched => owners.All(o => o != 0);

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

        if (!AllMatched && currentPlayer == null)
            throw new ArgumentException("La partida requiere un turno");

        CurrentPlayer = currentPlayer ?? 1;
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
