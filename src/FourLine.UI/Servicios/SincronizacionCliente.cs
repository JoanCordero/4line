using FourLine.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

namespace FourLine.UI.Servicios;

/// <summary>
/// HU-04: escucha los avisos de SignalR. El aviso solo dice que hubo un
/// cambio confirmado; la pagina vuelve a pedir el estado por HTTP.
/// Al reconectar, vuelve a suscribirse (el servidor revalida el acceso)
/// y avisa a la pagina para que recupere el estado vigente.
/// </summary>
public sealed class SincronizacionCliente : IAsyncDisposable
{
    private readonly ApiCliente api;
    private readonly JugadorActual jugador;
    private readonly SemaphoreSlim candado = new(1, 1);

    private HubConnection? conexion;
    private Guid? partidaSeguida;
    private string? sesionSeguida;

    public SincronizacionCliente(ApiCliente api, JugadorActual jugador)
    {
        this.api = api;
        this.jugador = jugador;
    }

    public event Func<Guid, int, Task>? PartidaActualizada;

    public event Func<string, Task>? SesionActualizada;

    /// <summary>Se dispara al recuperar la conexion o al perderla.</summary>
    public event Func<Task>? ConexionCambio;

    public bool Conectado => conexion?.State == HubConnectionState.Connected;

    public async Task SeguirPartidaAsync(Guid idPartida)
    {
        partidaSeguida = idPartida;
        await AsegurarConexionAsync();
        await conexion!.InvokeAsync(SincronizacionHub.MetodoSeguirPartida, idPartida);
    }

    public async Task SeguirSesionAsync(string codigo)
    {
        sesionSeguida = codigo;
        await AsegurarConexionAsync();
        await conexion!.InvokeAsync(SincronizacionHub.MetodoSeguirSesion, codigo);
    }

    private async Task AsegurarConexionAsync()
    {
        await candado.WaitAsync();

        try
        {
            if (conexion is not null)
            {
                if (conexion.State == HubConnectionState.Disconnected)
                    await conexion.StartAsync();

                return;
            }

            var url = new Uri(
                api.UrlBase,
                $"{SincronizacionHub.Ruta.TrimStart('/')}?jugador={jugador.Jugador?.IdJugador}");

            conexion = new HubConnectionBuilder()
                .WithUrl(url)
                .WithAutomaticReconnect()
                .Build();

            conexion.On<Guid, int>(SincronizacionHub.EventoPartidaActualizada, async (id, version) =>
            {
                if (PartidaActualizada is not null)
                    await PartidaActualizada.Invoke(id, version);
            });

            conexion.On<string>(SincronizacionHub.EventoSesionActualizada, async codigo =>
            {
                if (SesionActualizada is not null)
                    await SesionActualizada.Invoke(codigo);
            });

            conexion.Reconnecting += async _ => await AvisarConexionAsync();
            conexion.Closed += async _ => await AvisarConexionAsync();
            conexion.Reconnected += async _ =>
            {
                // CA-04.4: volver a validar el acceso y recuperar el estado.
                if (partidaSeguida is Guid id)
                    await conexion.InvokeAsync(SincronizacionHub.MetodoSeguirPartida, id);

                if (sesionSeguida is not null)
                    await conexion.InvokeAsync(SincronizacionHub.MetodoSeguirSesion, sesionSeguida);

                await AvisarConexionAsync();
            };

            await conexion.StartAsync();
        }
        finally
        {
            candado.Release();
        }
    }

    private async Task AvisarConexionAsync()
    {
        if (ConexionCambio is not null)
            await ConexionCambio.Invoke();
    }

    public async ValueTask DisposeAsync()
    {
        var actual = conexion;
        conexion = null;

        if (actual is not null)
            await actual.DisposeAsync();
    }
}
