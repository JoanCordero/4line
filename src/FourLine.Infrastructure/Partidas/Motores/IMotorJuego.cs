using FourLine.Contracts;

namespace FourLine.Infrastructure.Partidas.Motores;

/// <summary>
/// Contrato comun de los motores (RNF-02). PartidaService se encarga de la
/// identidad, el turno, la version y el guardado; cada motor aplica sus reglas
/// sobre el tablero privado que se guarda en estado_partida.
/// </summary>
public interface IMotorJuego
{
    /// <summary>Valor de la columna juego.tipo.</summary>
    string Tipo { get; }

    /// <summary>
    /// Parametros habilitados y su valor. Se guardan en partida.configuracion.
    /// </summary>
    IReadOnlyDictionary<string, int> Parametros { get; }

    string CrearTablero();

    JugadaMotor Jugar(string tablero, int posicion, JugadaRequest solicitud, DateTime ahora);

    /// <summary>
    /// Cambio pendiente que no depende de una jugada (por ejemplo, ocultar dos
    /// cartas diferentes). Null si no hay nada que resolver todavia.
    /// </summary>
    JugadaMotor? ResolverPendiente(string tablero, int posicionTurno, DateTime ahora) => null;

    /// <summary>Completa el estado publico, sin revelar informacion privada.</summary>
    EstadoPartidaDto Publicar(EstadoPartidaDto estado, string tablero, DateTime ahora);
}

/// <summary>
/// Resultado de aplicar una accion. Si Error tiene valor, nada cambia.
/// Turno es la posicion que juega ahora, o null si ya no hay turno.
/// </summary>
public sealed record JugadaMotor(
    string? Error,
    string Tablero,
    int? Turno,
    string Accion,
    bool Finalizada = false,
    int? Ganador = null)
{
    public static JugadaMotor Rechazada(string error) => new(error, string.Empty, null, "{}");
}
