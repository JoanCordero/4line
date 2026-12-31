using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FourLine.Contracts;

namespace FourLine.UI.Servicios;

/// <summary>
/// Cliente HTTP de la API de 4LINE, compartido por la web y el APK.
/// </summary>
public sealed class ApiCliente
{
    public const string NombreHttpClient = "FourLineApi";

    private const int ReintentosJugada = 3;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient http;
    private readonly JugadorActual jugador;

    public ApiCliente(IHttpClientFactory fabrica, JugadorActual jugador)
    {
        http = fabrica.CreateClient(NombreHttpClient);
        this.jugador = jugador;
    }

    public Uri UrlBase => http.BaseAddress!;

    public async Task<IReadOnlyList<JugadorDto>> ListarJugadoresAsync(CancellationToken ct = default)
    {
        return await EnviarAsync<List<JugadorDto>>(HttpMethod.Get, "api/jugadores", null, ct);
    }

    public Task<SesionDto> CrearSesionAsync(string juego, CancellationToken ct = default)
    {
        return EnviarAsync<SesionDto>(HttpMethod.Post, $"api/sesiones?juego={Uri.EscapeDataString(juego)}", null, ct);
    }

    public Task<SesionDto> ObtenerSesionAsync(string codigo, CancellationToken ct = default)
    {
        return EnviarAsync<SesionDto>(HttpMethod.Get, $"api/sesiones/{Uri.EscapeDataString(codigo)}", null, ct);
    }

    public Task<SesionDto> UnirseAsync(string codigo, CancellationToken ct = default)
    {
        return EnviarAsync<SesionDto>(HttpMethod.Post, $"api/sesiones/{Uri.EscapeDataString(codigo)}/unirse", null, ct);
    }

    /// <summary>Confirma el plan que el jugador esta viendo (idPlan).</summary>
    public Task<SesionDto> ConfirmarAsync(string codigo, Guid? idPlan, CancellationToken ct = default)
    {
        return EnviarAsync<SesionDto>(
            HttpMethod.Post,
            $"api/sesiones/{Uri.EscapeDataString(codigo)}/confirmar?plan={idPlan}",
            null,
            ct);
    }

    public Task<SesionDto> DecidirFinPartidaAsync(
        string codigo,
        Guid idPartidaTerminada,
        string decision,
        CancellationToken ct = default)
    {
        return EnviarAsync<SesionDto>(
            HttpMethod.Post,
            $"api/sesiones/{Uri.EscapeDataString(codigo)}/decidir/{idPartidaTerminada}",
            new DecisionFinPartidaRequest(decision),
            ct);
    }

    /// <summary>HU-10: reemplaza el plan de la sala (solo el creador).</summary>
    public Task<SesionDto> CambiarPlanAsync(string codigo, PlanRequest plan, CancellationToken ct = default)
    {
        return EnviarAsync<SesionDto>(HttpMethod.Put, $"api/sesiones/{Uri.EscapeDataString(codigo)}/plan", plan, ct);
    }

    /// <summary>
    /// HU-11: solicita iniciar la siguiente partida.
    /// </summary>
    public Task<SesionDto> ContinuarPartidaAsync(
        string codigo,
        Guid idPartidaTerminada,
        CancellationToken ct = default)
    {
        return EnviarAsync<SesionDto>(
            HttpMethod.Post,
            $"api/sesiones/{Uri.EscapeDataString(codigo)}/continuar/{idPartidaTerminada}",
            null,
            ct);
    }

    public Task<EstadoPartidaDto> ObtenerPartidaAsync(Guid idPartida, CancellationToken ct = default)
    {
        return EnviarAsync<EstadoPartidaDto>(HttpMethod.Get, $"api/partidas/{idPartida}", null, ct);
    }

    /// <summary>
    /// Envia una jugada. Si la red falla, reintenta con el MISMO IdAccion:
    /// el servidor reconoce el reintento y no duplica el movimiento.
    /// </summary>
    public Task<JugadaResponse> JugarAsync(Guid idPartida, int columna, int version, CancellationToken ct = default)
    {
        return EnviarJugadaAsync(idPartida, new JugadaRequest(Guid.NewGuid(), columna, version), ct);
    }

    /// <summary>HU-08: selecciona una carta de Memoria (1 a 16).</summary>
    public Task<JugadaResponse> SeleccionarCartaAsync(Guid idPartida, int carta, int version, CancellationToken ct = default)
    {
        return EnviarJugadaAsync(idPartida, new JugadaRequest(Guid.NewGuid(), 0, version, carta), ct);
    }

    /// <summary>HU-08: pide ocultar las dos cartas diferentes ya mostradas.</summary>
    public Task<EstadoPartidaDto> ResolverAsync(Guid idPartida, CancellationToken ct = default)
    {
        return EnviarAsync<EstadoPartidaDto>(HttpMethod.Post, $"api/partidas/{idPartida}/resolver", null, ct);
    }

    private async Task<JugadaResponse> EnviarJugadaAsync(Guid idPartida, JugadaRequest solicitud, CancellationToken ct)
    {
        for (int intento = 1; ; intento++)
        {
            try
            {
                using var mensaje = Crear(HttpMethod.Post, $"api/partidas/{idPartida}/jugadas", solicitud);
                using var respuesta = await http.SendAsync(mensaje, ct);

                if (respuesta.StatusCode is HttpStatusCode.OK
                    or HttpStatusCode.Conflict
                    or HttpStatusCode.UnprocessableEntity
                    or HttpStatusCode.Forbidden)
                {
                    var cuerpo = await respuesta.Content.ReadFromJsonAsync<JugadaResponse>(Json, ct);

                    if (cuerpo is not null)
                        return cuerpo;
                }

                throw await ErrorAsync(respuesta, ct);
            }
            catch (HttpRequestException) when (intento < ReintentosJugada)
            {
                await Task.Delay(300 * intento, ct);
            }
        }
    }

    private async Task<T> EnviarAsync<T>(HttpMethod metodo, string ruta, object? cuerpo, CancellationToken ct)
    {
        using var mensaje = Crear(metodo, ruta, cuerpo);
        using var respuesta = await http.SendAsync(mensaje, ct);

        if (!respuesta.IsSuccessStatusCode)
            throw await ErrorAsync(respuesta, ct);

        return await respuesta.Content.ReadFromJsonAsync<T>(Json, ct)
            ?? throw new ApiException(respuesta.StatusCode, "respuesta_vacia", "La API no devolvio datos.");
    }

    private HttpRequestMessage Crear(HttpMethod metodo, string ruta, object? cuerpo)
    {
        var mensaje = new HttpRequestMessage(metodo, ruta);

        if (jugador.Jugador is not null)
            mensaje.Headers.Add(EncabezadosApi.Jugador, jugador.Jugador.IdJugador.ToString());

        if (cuerpo is not null)
            mensaje.Content = JsonContent.Create(cuerpo, options: Json);

        return mensaje;
    }

    private static async Task<ApiException> ErrorAsync(HttpResponseMessage respuesta, CancellationToken ct)
    {
        try
        {
            var error = await respuesta.Content.ReadFromJsonAsync<ErrorDto>(Json, ct);

            if (error is not null && !string.IsNullOrEmpty(error.Mensaje))
                return new ApiException(respuesta.StatusCode, error.Codigo, error.Mensaje);
        }
        catch (JsonException)
        {
        }

        return new ApiException(
            respuesta.StatusCode,
            "http_" + (int)respuesta.StatusCode,
            $"La API respondio {(int)respuesta.StatusCode}.");
    }

    public async Task<IReadOnlyList<SesionDto>>
        ListarMisSesionesAsync(
            CancellationToken ct = default)
    {
        return await EnviarAsync<List<SesionDto>>(
            HttpMethod.Get,
            "api/sesiones/mias",
            null,
            ct);
    }

    public Task<SesionDto> ReanudarSesionAsync(
        string codigo,
        bool aceptar,
        CancellationToken ct = default)
    {
        return EnviarAsync<SesionDto>(
            HttpMethod.Post,
            $"api/sesiones/{Uri.EscapeDataString(codigo)}/reanudar",
            new ReanudacionRequest(aceptar),
            ct);
    }

    public Task<SesionDto> SolicitarSuspensionAsync(
        string codigo,
        bool aceptar,
        CancellationToken ct = default)
    {
        return EnviarAsync<SesionDto>(
            HttpMethod.Post,
            $"api/sesiones/{Uri.EscapeDataString(codigo)}/suspension",
            new SuspensionRequest(aceptar),
            ct);
    }
}
