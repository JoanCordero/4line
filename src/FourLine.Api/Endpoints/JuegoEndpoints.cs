using FourLine.Api.Hubs;
using FourLine.Contracts;
using FourLine.Infrastructure;
using FourLine.Infrastructure.Partidas;
using FourLine.Infrastructure.Sesiones;
using Microsoft.AspNetCore.SignalR;

namespace FourLine.Api.Endpoints;

/// <summary>
/// HU-04 a HU-08 y HU-10: API HTTP de sesiones y jugadas.
/// </summary>
public static class JuegoEndpoints
{
    public static IEndpointRouteBuilder MapJuegoEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api")
            .AddEndpointFilter(ManejarErroresAsync);

        api.MapGet("/jugadores", async (HttpContext http, SesionService sesiones, CancellationToken ct) =>
        {
            if (!IdentidadPrueba.Permitida(http.RequestServices.GetRequiredService<IConfiguration>()))
                return Results.NotFound();

            return Results.Ok(await sesiones.ListarJugadoresAsync(ct));
        });

        // HU-05 y HU-07 (juego elegido; sin indicarlo, Cuatro en Linea)
        api.MapPost("/sesiones", async (
            string? juego,
            HttpContext http,
            SesionService sesiones,
            CancellationToken ct) =>
        {
            if (IdentidadPrueba.DesdeHttp(http) is not Guid idJugador)
                return SinIdentidad();

            var sesion = await sesiones.CrearAsync(idJugador, juego ?? TiposJuego.CuatroEnLinea, ct);
            return Results.Created($"/api/sesiones/{sesion.Codigo}", sesion);
        });

        api.MapGet("/sesiones/{codigo}", async (
            string codigo,
            HttpContext http,
            SesionService sesiones,
            CancellationToken ct) =>
        {
            if (IdentidadPrueba.DesdeHttp(http) is not Guid idJugador)
                return SinIdentidad();

            var sesion = await sesiones.ObtenerParaJugadorAsync(
                codigo, idJugador, ct);

            return Results.Ok(sesion);
        });

        // HU-06
        api.MapPost("/sesiones/{codigo}/unirse", async (
            string codigo,
            HttpContext http,
            SesionService sesiones,
            IHubContext<JuegoHub> hub,
            CancellationToken ct) =>
        {
            if (IdentidadPrueba.DesdeHttp(http) is not Guid idJugador)
                return SinIdentidad();

            var sesion = await sesiones.UnirseAsync(codigo, idJugador, ct);
            await AnunciarSesionAsync(hub, sesion);
            return Results.Ok(sesion);
        });

        // HU-10
        api.MapPut("/sesiones/{codigo}/plan", async (
            string codigo,
            PlanRequest plan,
            HttpContext http,
            SesionService sesiones,
            IHubContext<JuegoHub> hub,
            CancellationToken ct) =>
        {
            if (IdentidadPrueba.DesdeHttp(http) is not Guid idJugador)
                return SinIdentidad();

            var sesion = await sesiones.CambiarPlanAsync(codigo, idJugador, plan, ct);
            await AnunciarSesionAsync(hub, sesion);
            return Results.Ok(sesion);
        });

        api.MapPost("/sesiones/{codigo}/confirmar", async (
            string codigo,
            Guid? plan,
            HttpContext http,
            SesionService sesiones,
            IHubContext<JuegoHub> hub,
            CancellationToken ct) =>
        {
            if (IdentidadPrueba.DesdeHttp(http) is not Guid idJugador)
                return SinIdentidad();

            var sesion = await sesiones.ConfirmarAsync(codigo, idJugador, plan, ct);
            await AnunciarSesionAsync(hub, sesion);
            return Results.Ok(sesion);
        });

        // HU-11: continuar con la siguiente partida.
        api.MapPost("/sesiones/{codigo}/continuar/{idPartidaTerminada:guid}", async (
            string codigo,
            Guid idPartidaTerminada,
            HttpContext http,
            SesionService sesiones,
            IHubContext<JuegoHub> hub,
            CancellationToken ct) =>
        {
            if (IdentidadPrueba.DesdeHttp(http) is not Guid idJugador)
                return SinIdentidad();

            var sesion = await sesiones.ContinuarPartidaAsync(
                codigo,
                idJugador,
                idPartidaTerminada,
                ct);

            await AnunciarSesionAsync(hub, sesion);

            // Notificar a ambos jugadores de la partida anterior.
            await hub.Clients
                .Group(JuegoHub.GrupoPartida(idPartidaTerminada))
                .SendAsync(
                    SincronizacionHub.EventoSesionActualizada,
                    sesion.Codigo);

            return Results.Ok(sesion);
        });

        // HU-04
        api.MapGet("/partidas/{idPartida:guid}", async (
            Guid idPartida,
            HttpContext http,
            PartidaService partidas,
            CancellationToken ct) =>
        {
            if (IdentidadPrueba.DesdeHttp(http) is not Guid idJugador)
                return SinIdentidad();

            return Results.Ok(await partidas.ObtenerEstadoAsync(idPartida, idJugador, ct));
        });

        api.MapPost("/partidas/{idPartida:guid}/jugadas", async (
            Guid idPartida,
            JugadaRequest solicitud,
            HttpContext http,
            PartidaService partidas,
            IHubContext<JuegoHub> hub,
            CancellationToken ct) =>
        {
            if (IdentidadPrueba.DesdeHttp(http) is not Guid idJugador)
                return SinIdentidad();

            var respuesta = await partidas.JugarAsync(idPartida, idJugador, solicitud, ct);

            if (respuesta.Aplicada && respuesta.Estado is not null)
            {
                // El cambio ya esta guardado: recien ahora se anuncia (RNF-03).
                await AnunciarPartidaAsync(hub, respuesta.Estado);
            }

            return respuesta.Resultado switch
            {
                ResultadoJugada.Aplicada => Results.Ok(respuesta),
                ResultadoJugada.Repetida => Results.Ok(respuesta),
                ResultadoJugada.NoParticipante => Results.Json(respuesta, statusCode: StatusCodes.Status403Forbidden),
                ResultadoJugada.NoEncontrada => Results.NotFound(respuesta),
                ResultadoJugada.Invalida => Results.UnprocessableEntity(respuesta),
                _ => Results.Conflict(respuesta)
            };
        });

        // HU-08 (CA-08.2): ocultar dos cartas diferentes y ceder el turno.
        api.MapPost("/partidas/{idPartida:guid}/resolver", async (
            Guid idPartida,
            HttpContext http,
            PartidaService partidas,
            IHubContext<JuegoHub> hub,
            CancellationToken ct) =>
        {
            if (IdentidadPrueba.DesdeHttp(http) is not Guid idJugador)
                return SinIdentidad();

            var (estado, cambio) = await partidas.ResolverAsync(idPartida, idJugador, ct);

            if (cambio)
                await AnunciarPartidaAsync(hub, estado);

            return Results.Ok(estado);
        });

        // HU-11: decisiones al finalizar una partida.
        api.MapPost(
            "/sesiones/{codigo}/decidir/{idPartidaTerminada:guid}",
            async (
                string codigo,
                Guid idPartidaTerminada,
                DecisionFinPartidaRequest solicitud,
                HttpContext http,
                SesionService sesiones,
                IHubContext<JuegoHub> hub,
                CancellationToken ct) =>
        {
            if (IdentidadPrueba.DesdeHttp(http) is not Guid idJugador)
                return SinIdentidad();

            var sesion = await sesiones.DecidirFinPartidaAsync(
                codigo,
                idJugador,
                idPartidaTerminada,
                solicitud.Decision,
                ct);

            await AnunciarSesionAsync(hub, sesion);

            await hub.Clients
                .Group(JuegoHub.GrupoPartida(idPartidaTerminada))
                .SendAsync(
                    SincronizacionHub.EventoSesionActualizada,
                    sesion.Codigo);

            return Results.Ok(sesion);
        });

        // HU-13: sesiones no finalizadas del jugador.
        api.MapGet("/sesiones/mias", async (
            HttpContext http,
            SesionService sesiones,
            CancellationToken ct) =>
        {
            if (IdentidadPrueba.DesdeHttp(http) is not Guid idJugador)
                return SinIdentidad();

            var resultado = await sesiones
                .ListarNoFinalizadasAsync(idJugador, ct);

            return Results.Ok(resultado);
        });

        // HU-13: reanudacion bilateral.
        api.MapPost("/sesiones/{codigo}/reanudar", async (
            string codigo,
            ReanudacionRequest solicitud,
            HttpContext http,
            SesionService sesiones,
            IHubContext<JuegoHub> hub,
            CancellationToken ct) =>
        {
            if (IdentidadPrueba.DesdeHttp(http) is not Guid idJugador)
                return SinIdentidad();

            var sesion = await sesiones.ReanudarAsync(
                codigo,
                idJugador,
                solicitud.Aceptar,
                ct);

            await AnunciarSesionAsync(hub, sesion);

            if (sesion.IdPartidaActual is Guid idPartida)
            {
                await hub.Clients
                    .Group(JuegoHub.GrupoPartida(idPartida))
                    .SendAsync(
                        SincronizacionHub.EventoSesionActualizada,
                        sesion.Codigo);
            }

            return Results.Ok(sesion);
        });


        // HU-12: suspension de sesiones por mutuo acuerdo.
        api.MapPost("/sesiones/{codigo}/suspension", async (
            string codigo,
            SuspensionRequest solicitud,
            HttpContext http,
            SesionService sesiones,
            IHubContext<JuegoHub> hub,
            CancellationToken ct) =>
        {
            if (IdentidadPrueba.DesdeHttp(http) is not Guid idJugador)
                return SinIdentidad();

            var sesion = await sesiones.SolicitarSuspensionAsync(
                codigo,
                idJugador,
                solicitud.Aceptar,
                ct);

            await AnunciarSesionAsync(hub, sesion);

            if (sesion.IdPartidaActual is Guid idPartida)
            {
                await hub.Clients
                    .Group(JuegoHub.GrupoPartida(idPartida))
                    .SendAsync(
                        SincronizacionHub.EventoSesionActualizada,
                        sesion.Codigo);
            }

            return Results.Ok(sesion);
        });

        return app;
    }

    // Sin CancellationToken: si quien jugo se desconecta, el rival igual se entera.
    private static Task AnunciarPartidaAsync(IHubContext<JuegoHub> hub, EstadoPartidaDto estado)
    {
        return hub.Clients
            .Group(JuegoHub.GrupoPartida(estado.IdPartida))
            .SendAsync(SincronizacionHub.EventoPartidaActualizada, estado.IdPartida, estado.Version);
    }

    private static Task AnunciarSesionAsync(IHubContext<JuegoHub> hub, SesionDto sesion)
    {
        return hub.Clients
            .Group(JuegoHub.GrupoSesion(sesion.Codigo))
            .SendAsync(SincronizacionHub.EventoSesionActualizada, sesion.Codigo);
    }

    private static IResult SinIdentidad()
    {
        return Results.Json(
            new ErrorDto("sin_identidad", $"Falta el encabezado {EncabezadosApi.Jugador} con un jugador valido."),
            statusCode: StatusCodes.Status401Unauthorized);
    }

    private static async ValueTask<object?> ManejarErroresAsync(
        EndpointFilterInvocationContext contexto,
        EndpointFilterDelegate siguiente)
    {
        try
        {
            return await siguiente(contexto);
        }
        catch (ReglaNegocioException ex)
        {
            int estado = ex.Tipo switch
            {
                TipoError.NoEncontrado => StatusCodes.Status404NotFound,
                TipoError.Invalido => StatusCodes.Status400BadRequest,
                TipoError.Prohibido => StatusCodes.Status403Forbidden,
                _ => StatusCodes.Status409Conflict
            };

            return Results.Json(new ErrorDto(ex.Codigo, ex.Message), statusCode: estado);
        }
    }
}
