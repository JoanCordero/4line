using FourLine.Contracts;
using FourLine.Infrastructure;
using FourLine.Infrastructure.Sesiones;

namespace FourLine.Api.Endpoints;

/// <summary>
/// API HTTP de sesiones (HU-05).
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

        // HU-05
        api.MapPost("/sesiones", async (
            HttpContext http,
            SesionService sesiones,
            CancellationToken ct) =>
        {
            if (IdentidadPrueba.DesdeHttp(http) is not Guid idJugador)
                return SinIdentidad();

            var sesion = await sesiones.CrearAsync(idJugador, ct);
            return Results.Created($"/api/sesiones/{sesion.Codigo}", sesion);
        });

        api.MapGet("/sesiones/{codigo}", async (
            string codigo,
            SesionService sesiones,
            CancellationToken ct) =>
        {
            return Results.Ok(await sesiones.ObtenerAsync(codigo, ct));
        });

        return app;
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
