namespace FourLine.Contracts;

/// <summary>
/// Estados posibles de una sesion (coinciden con el CHECK de fourline.sesion).
/// </summary>
public static class EstadosSesion
{
    public const string EnEspera = "EN_ESPERA";
    public const string Lista = "LISTA";
    public const string EnCurso = "EN_CURSO";
    public const string Suspendida = "SUSPENDIDA";
    public const string Finalizada = "FINALIZADA";
    public const string Cancelada = "CANCELADA";
}

public sealed record JugadorDto(Guid IdJugador, string NombreUsuario);

public sealed record ParticipanteDto(
    Guid IdParticipante,
    Guid IdJugador,
    string NombreUsuario,
    int Posicion,
    bool Confirmado);

public sealed record SesionDto(
    Guid IdSesion,
    string Codigo,
    string Estado,
    DateTime FechaCreacion,
    IReadOnlyList<ParticipanteDto> Participantes,
    Guid? IdPartidaActual,
    string Juego,
    int CantidadPartidas)
{
    public int PlazasLibres => 2 - Participantes.Count;
}

/// <summary>
/// Respuesta de error comun de la API. Cuando el error se refiere a una
/// partida, incluye el estado confirmado para que el cliente se corrija.
/// </summary>
public sealed record ErrorDto(string Codigo, string Mensaje);
