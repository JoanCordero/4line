using FourLine.Infrastructure;
using FourLine.Contracts;
using FourLine.Infrastructure.Partidas;
using FourLine.Infrastructure.Sesiones;
using Microsoft.AspNetCore.SignalR;

namespace FourLine.Api.Hubs;

/// <summary>
/// HU-04 (CA-04.3 y CA-04.4): SignalR solo anuncia que hay un cambio
/// confirmado. Los clientes vuelven a pedir el estado por HTTP.
/// Al reconectar, el cliente vuelve a llamar SeguirPartida y el servidor
/// vuelve a validar que pertenece a la partida.
/// </summary>
public sealed class JuegoHub : Hub
{
    private readonly PartidaService partidas;
    private readonly SesionService sesiones;
    public JuegoHub(
        PartidaService partidas,
        SesionService sesiones)
    {
        this.partidas = partidas;
        this.sesiones = sesiones;
    }

    public static string GrupoPartida(Guid idPartida) => $"partida-{idPartida}";

    public static string GrupoSesion(string codigo) => $"sesion-{SesionService.NormalizarCodigo(codigo)}";

    [HubMethodName(SincronizacionHub.MetodoSeguirPartida)]
    public async Task SeguirPartida(Guid idPartida)
    {
        var idJugador = IdentidadPrueba.DesdeHub(Context);

        if (idJugador is null || !await partidas.EsParticipanteAsync(idPartida, idJugador.Value))
            throw new HubException("El jugador no pertenece a esta partida.");

        await Groups.AddToGroupAsync(Context.ConnectionId, GrupoPartida(idPartida));
    }

    [HubMethodName(SincronizacionHub.MetodoSeguirSesion)]
    public async Task SeguirSesion(string codigo)
    {
        var idJugador = IdentidadPrueba.DesdeHub(Context);

        if (idJugador is null)
            throw new HubException("Jugador no identificado.");

        try
        {
            await sesiones.ObtenerParaJugadorAsync(
                codigo,
                idJugador.Value,
                Context.ConnectionAborted);
        }
        catch (ReglaNegocioException ex)
        {
            throw new HubException(ex.Message);
        }

        await Groups.AddToGroupAsync(
            Context.ConnectionId,
            GrupoSesion(codigo));
    }
}
