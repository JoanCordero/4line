namespace FourLine.Contracts;

/// <summary>
/// Nombres compartidos entre el hub de SignalR y los clientes.
/// SignalR solo anuncia cambios confirmados; el estado se lee por HTTP.
/// </summary>
public static class SincronizacionHub
{
    public const string Ruta = "/hubs/juego";
    public const string EventoPartidaActualizada = "PartidaActualizada";
    public const string EventoSesionActualizada = "SesionActualizada";
    public const string MetodoSeguirPartida = "SeguirPartida";
    public const string MetodoSeguirSesion = "SeguirSesion";
}
