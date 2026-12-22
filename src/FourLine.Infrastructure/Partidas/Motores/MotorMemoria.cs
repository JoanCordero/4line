using System.Text.Json;
using FourLine.Contracts;
using FourLine.Domain.Games.Memory;

namespace FourLine.Infrastructure.Partidas.Motores;

/// <summary>
/// HU-07, HU-08 y HU-09: conecta el motor de Memoria con PartidaService. La distribucion
/// completa vive solo en estado_partida; Publicar entrega la vista publica.
/// </summary>
public sealed class MotorMemoria : IMotorJuego
{
    /// <summary>Tiempo que se muestran dos cartas diferentes (CA-08.2).</summary>
    public static readonly TimeSpan TiempoVisible = TimeSpan.FromSeconds(2);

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

    public string CrearTablero() => Serializar(new MemoryBoard(repartir()), null);

    public JugadaMotor Jugar(string tablero, int posicion, JugadaRequest solicitud, DateTime ahora)
    {
        var (motor, _) = Leer(tablero, posicion);

        if (motor.IsResolving)
            return JugadaMotor.Rechazada("Esperá a que se oculten las cartas.");

        if (solicitud.Carta is not int carta)
            return JugadaMotor.Rechazada("Falta indicar la carta.");

        var resultado = motor.TrySelect(posicion, carta);

        if (resultado == SelectionResult.Rejected)
            return JugadaMotor.Rechazada("Esa carta no se puede seleccionar.");

        DateTime? ocultarEn = resultado == SelectionResult.Mismatch ? ahora + TiempoVisible : null;

        return new JugadaMotor(
            null,
            Serializar(motor, ocultarEn),
            motor.IsFinished ? null : motor.CurrentPlayer,
            JsonSerializer.Serialize(new { carta, resultado = resultado.ToString() }),
            motor.IsFinished,
            motor.Winner);
    }

    public JugadaMotor? ResolverPendiente(string tablero, int posicionTurno, DateTime ahora)
    {
        var (motor, ocultarEn) = Leer(tablero, posicionTurno);

        if (!motor.IsResolving || ahora < ocultarEn)
            return null;

        motor.HideRevealed();

        return new JugadaMotor(null, Serializar(motor, null), motor.CurrentPlayer, "{}");
    }

    public EstadoPartidaDto Publicar(EstadoPartidaDto estado, string tablero, DateTime ahora)
    {
        var (motor, ocultarEn) = Leer(tablero, estado.TurnoPosicion);

        var cartas = Enumerable.Range(1, MemoryBoard.Cards)
            .Select(numero => PublicarCarta(motor, numero))
            .ToList();

        int? ms = motor.IsResolving && ocultarEn is DateTime limite
            ? (int)Math.Max(0, Math.Ceiling((limite - ahora).TotalMilliseconds))
            : null;

        return estado with
        {
            GanadorPosicion = motor.Winner,
            Empate = motor.IsDraw,
            Memoria = new EstadoMemoriaDto(
                MemoryBoard.Rows,
                MemoryBoard.Columns,
                cartas,
                motor.PairsOf(1),
                motor.PairsOf(2),
                ms)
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

    private static string Serializar(MemoryBoard motor, DateTime? ocultarEn)
    {
        return JsonSerializer.Serialize(
            new TableroMemoria(motor.GetCards(), motor.GetOwners(), motor.GetRevealed(), ocultarEn),
            Json);
    }

    private static (MemoryBoard Motor, DateTime? OcultarEn) Leer(string json, int? turno)
    {
        var tablero = JsonSerializer.Deserialize<TableroMemoria>(json, Json)
            ?? throw new InvalidOperationException("Tablero vacio en la base de datos");

        return (
            new MemoryBoard(tablero.Cartas, tablero.Duenos, tablero.Visibles, turno),
            tablero.OcultarEn);
    }

    // Formato privado de la columna jsonb "tablero" para Memoria.
    private sealed record TableroMemoria(int[] Cartas, int[] Duenos, int[] Visibles, DateTime? OcultarEn);
}
