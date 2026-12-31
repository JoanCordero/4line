using FourLine.Contracts;
using FourLine.Infrastructure.Partidas;
using FourLine.Infrastructure.Persistence;
using FourLine.Infrastructure.Sesiones;
using Microsoft.EntityFrameworkCore;
using static FourLine.Infrastructure.Tests.BaseDatosPrueba;

namespace FourLine.Infrastructure.Tests;

public class RevanchaTests
{
    private readonly DbContextOptions<FourLineDbContext>
        opciones = CrearOpciones();

    private SesionService Sesiones() =>
        new(new FourLineDbContext(opciones));

    private PartidaService Partidas() =>
        new(new FourLineDbContext(opciones));

    private async Task<(string Codigo, Guid IdPartida)>
        PrepararPartidaTerminadaAsync(bool conPendiente)
    {
        var sesion = await Sesiones().CrearAsync(Joan);

        await Sesiones().UnirseAsync(sesion.Codigo, Jimena);

        if (conPendiente)
        {
            await Sesiones().CambiarPlanAsync(
                sesion.Codigo,
                Joan,
                new PlanRequest([
                    new BloquePlanDto(
                        TiposJuego.CuatroEnLinea, 1),
                    new BloquePlanDto(
                        TiposJuego.Memoria, 1)
                ]));
        }

        await Sesiones().ConfirmarAsync(sesion.Codigo, Joan);

        sesion = await Sesiones().ConfirmarAsync(
            sesion.Codigo, Jimena);

        Guid partida = sesion.IdPartidaActual!.Value;

        int[] columnas = [1, 2, 1, 2, 1, 2, 1];

        for (int i = 0; i < columnas.Length; i++)
        {
            var jugador = i % 2 == 0 ? Joan : Jimena;

            var respuesta = await Partidas().JugarAsync(
                partida,
                jugador,
                new JugadaRequest(
                    Guid.NewGuid(),
                    columnas[i],
                    i));

            Assert.Equal(
                ResultadoJugada.Aplicada,
                respuesta.Resultado);
        }

        return (sesion.Codigo, partida);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Revancha_RequiereAmbosJugadores(
        bool conPendiente)
    {
        var (codigo, primera) =
            await PrepararPartidaTerminadaAsync(conPendiente);

        // Solo Joan solicita la revancha.
        var solicitud = await Sesiones().DecidirFinPartidaAsync(
            codigo,
            Joan,
            primera,
            DecisionesFinPartida.Revancha);

        Assert.Equal<Guid?>(
            primera, solicitud.IdPartidaActual);

        Assert.Equal(
            conPendiente ? 2 : 1,
            solicitud.CantidadPartidas);

        Assert.Equal(
            DecisionesFinPartida.Revancha,
            solicitud.Plan![0].DecisionPosicion1);

        Assert.Null(
            solicitud.Plan[0].DecisionPosicion2);

        // Jimena acepta la revancha.
        var sesion = await Sesiones().DecidirFinPartidaAsync(
            codigo,
            Jimena,
            primera,
            DecisionesFinPartida.Revancha);

        Assert.Equal(
            EstadosSesion.EnCurso,
            sesion.Estado);

        Assert.Equal(
            conPendiente ? 3 : 2,
            sesion.CantidadPartidas);

        Assert.Equal<Guid?>(
            primera,
            sesion.Plan![1].IdPartidaOrigen);

        Assert.Equal(
            TiposJuego.CuatroEnLinea,
            sesion.Plan[1].Juego);

        Assert.Equal(
            EstadosPartida.Finalizada,
            sesion.Plan[0].Estado);

        Assert.Equal(
            EstadosPartida.EnCurso,
            sesion.Plan[1].Estado);

        if (conPendiente)
        {
            Assert.Equal(
                TiposJuego.Memoria,
                sesion.Plan[2].Juego);

            Assert.Equal(
                3,
                sesion.Plan[2].Numero);

            Assert.Equal(
                EstadosPartida.Pendiente,
                sesion.Plan[2].Estado);
        }

        Guid revancha = sesion.IdPartidaActual!.Value;

        var estado = await Partidas().ObtenerEstadoAsync(
            revancha, Joan);

        Assert.Equal(2, estado.NumeroPartida);
        Assert.Equal(2, estado.TurnoPosicion);
        Assert.Equal(0, estado.Version);

        Assert.All(estado.Tablero, fila =>
            Assert.All(fila, celda => Assert.Equal(0, celda)));

        // Repetir la solicitud no crea otra revancha.
        var repetida = await Sesiones().DecidirFinPartidaAsync(
            codigo,
            Jimena,
            primera,
            DecisionesFinPartida.Revancha);

        Assert.Equal<Guid?>(
            revancha,
            repetida.IdPartidaActual);

        Assert.Equal(
            sesion.CantidadPartidas,
            repetida.CantidadPartidas);

        // Se conservan los resultados de la primera partida.
        using var db = new FourLineDbContext(opciones);

        Assert.Equal(
            2,
            await db.Resultados.CountAsync(
                r => r.IdPartida == primera));
    }

    [Fact]
    public async Task Revancha_RechazadaPermiteContinuar()
    {
        var (codigo, primera) =
            await PrepararPartidaTerminadaAsync(true);

        await Sesiones().DecidirFinPartidaAsync(
            codigo,
            Joan,
            primera,
            DecisionesFinPartida.Revancha);

        await Sesiones().DecidirFinPartidaAsync(
            codigo,
            Jimena,
            primera,
            DecisionesFinPartida.Menu);

        var error = await Assert.ThrowsAsync<ReglaNegocioException>(
            () => Sesiones().DecidirFinPartidaAsync(
                codigo,
                Joan,
                primera,
                DecisionesFinPartida.Revancha));

        Assert.Equal(
            "revancha_rechazada",
            error.Codigo);

        var actualizada =
            await Sesiones().ContinuarPartidaAsync(
                codigo,
                Joan,
                primera);

        Assert.Equal(
            2,
            actualizada.CantidadPartidas);

        Assert.Equal(
            TiposJuego.Memoria,
            actualizada.Plan![1].Juego);

        Assert.Equal(
            EstadosPartida.EnCurso,
            actualizada.Plan[1].Estado);
    }
}
