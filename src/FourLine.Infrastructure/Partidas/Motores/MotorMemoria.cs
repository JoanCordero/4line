using System.Text.Json;
using FourLine.Contracts;
using FourLine.Domain.Games.Memory;

namespace FourLine.Infrastructure.Partidas.Motores;

/// <summary>
/// HU-07: conecta el motor de Memoria con PartidaService. La distribucion
/// completa vive solo en estado_partida; Publicar entrega la vista publica.
/// </summary>
public sealed class MotorMemoria : IMotorJuego
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly Func<int[]> repartir;

    public MotorMemoria()
        : this(MemoryDeck.Shuffle)
    {
    }

    public MotorMemoria(Func<int[]> repartir)
    {
        this.repartir = repartir;
    }

    public string Tipo => TiposJuego.Memoria;

    public IReadOnlyDictionary<string, int> Parametros { get; } = new Dictionary<string, int>
    {
        ["filas"] = MemoryBoard.Rows,
        ["columnas"] = MemoryBoard.Columns
    };

    public string CrearTablero() => Serializar(new MemoryBoard(repartir()));

    // HU-08 agrega la seleccion y comparacion de cartas.
    public JugadaMotor Jugar(string tablero, int posicion, JugadaRequest solicitud, DateTime ahora) =>
        JugadaMotor.Rechazada("Todavía no se pueden seleccionar cartas.");

    public EstadoPartidaDto Publicar(EstadoPartidaDto estado, string tablero, DateTime ahora)
    {
        var motor = Leer(tablero, estado.TurnoPosicion);

        var cartas = Enumerable.Range(1, MemoryBoard.Cards)
            .Select(numero => PublicarCarta(motor, numero))
            .ToList();

        return estado with
        {
            Memoria = new EstadoMemoriaDto(
                MemoryBoard.Rows,
                MemoryBoard.Columns,
                cartas,
                motor.PairsOf(1),
                motor.PairsOf(2))
        };
    }

    private static CartaDto PublicarCarta(MemoryBoard motor, int numero)
    {
        int? valor = motor.VisibleValue(numero);

        if (valor is null)
            return new CartaDto(numero, EstadosCarta.Oculta, null, null);

        int jugador = motor.OwnerOf(numero);

        return jugador == 0
            ? new CartaDto(numero, EstadosCarta.Visible, valor, null)
            : new CartaDto(numero, EstadosCarta.Emparejada, valor, jugador);
    }

    private static string Serializar(MemoryBoard motor)
    {
        return JsonSerializer.Serialize(
            new TableroMemoria(motor.GetCards(), motor.GetOwners(), motor.GetRevealed()),
            Json);
    }

    private static MemoryBoard Leer(string json, int? turno)
    {
        var tablero = JsonSerializer.Deserialize<TableroMemoria>(json, Json)
            ?? throw new InvalidOperationException("Tablero vacio en la base de datos");

        return new MemoryBoard(tablero.Cartas, tablero.Duenos, tablero.Visibles, turno);
    }

    // Formato privado de la columna jsonb "tablero" para Memoria.
    private sealed record TableroMemoria(int[] Cartas, int[] Duenos, int[] Visibles);
}
