using System.Text.Json.Serialization;

namespace FourLine.Contracts;

/// <summary>
/// Estado confirmado por el servidor. El cliente solo lo representa.
/// Juego indica cual vista usar: Tablero (Cuatro en Linea: filas de arriba hacia
/// abajo, 0 = vacia, 1 y 2 = posicion del jugador) o Memoria (HU-08).
/// </summary>
public sealed record EstadoPartidaDto(
    Guid IdPartida,
    Guid IdSesion,
    int NumeroPartida,
    string Estado,
    int Version,
    int[][] Tablero,
    int? TurnoPosicion,
    int? GanadorPosicion,
    bool Empate,
    IReadOnlyList<ParticipanteDto> Participantes,
    UltimaJugadaDto? UltimaJugada,
    string Juego = TiposJuego.CuatroEnLinea,
    EstadoMemoriaDto? Memoria = null,
    string CodigoSesion = "",
    int CantidadPartidas = 1,
    int PartidasPendientes = 0,
    Guid? IdPartidaActual = null,
    IReadOnlyList<MarcadorJugadorDto>? Marcador = null,
    string EstadoSesion = EstadosSesion.EnCurso);
    
public sealed record MarcadorJugadorDto(
    int Posicion,
    int Victorias,
    int Derrotas,
    int Empates);
public sealed record UltimaJugadaDto(int NumeroJugada, int Posicion, int Columna, int Fila);

/// <summary>
/// Accion enviada por el cliente: Columna en Cuatro en Linea, Carta (1 a 16)
/// en Memoria.
/// IdAccion lo genera el cliente una sola vez por intento de jugada y se
/// reutiliza en los reintentos, para que el servidor no duplique la jugada.
/// Version es la version del estado que el cliente estaba viendo.
/// </summary>
public sealed record JugadaRequest(Guid IdAccion, int Columna, int Version, int? Carta = null);

[JsonConverter(typeof(JsonStringEnumConverter<ResultadoJugada>))]
public enum ResultadoJugada
{
    Aplicada,
    Repetida,
    EstadoDesactualizado,
    FueraDeTurno,
    Invalida,
    PartidaFinalizada,
    NoParticipante,
    NoEncontrada,
    SesionNoDisponible
}

public sealed record JugadaResponse(
    ResultadoJugada Resultado,
    string Mensaje,
    EstadoPartidaDto? Estado)
{
    public bool Aplicada => Resultado == ResultadoJugada.Aplicada;
}
