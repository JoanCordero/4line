using FourLine.Contracts;
using FourLine.Infrastructure.Partidas;
using FourLine.Infrastructure.Persistence;
using FourLine.Infrastructure.Sesiones;
using Microsoft.EntityFrameworkCore;
using static FourLine.Infrastructure.Tests.BaseDatosPrueba;

namespace FourLine.Infrastructure.Tests;

public class SuspensionTests
{
    private readonly DbContextOptions<FourLineDbContext> opciones =
        CrearOpciones();

    private SesionService Sesiones() =>
        new(new FourLineDbContext(opciones));

    private PartidaService Partidas() =>
        new(new FourLineDbContext(opciones));

    private async Task<SesionDto> IniciarAsync()
    {
        var sesiones = Sesiones();

        var sesion = await sesiones.CrearAsync(Joan);

        await sesiones.UnirseAsync(sesion.Codigo, Jimena);

        await sesiones.ConfirmarAsync(sesion.Codigo, Joan);

        return await sesiones.ConfirmarAsync(
            sesion.Codigo, Jimena);
    }

    [Fact]
    public async Task Suspension_RequiereAmbosJugadores()
    {
        var sesion = await IniciarAsync();

        var primera = await Sesiones().SolicitarSuspensionAsync(
            sesion.Codigo, Joan, true);

        Assert.Equal(EstadosSesion.EnCurso, primera.Estado);

        var segunda = await Sesiones().SolicitarSuspensionAsync(
            sesion.Codigo, Jimena, true);

        Assert.Equal(EstadosSesion.Suspendida, segunda.Estado);
    }

    [Fact]
    public async Task Suspension_ConservaTableroYBloqueaJugadas()
    {
        var sesion = await IniciarAsync();

        var idPartida = sesion.IdPartidaActual!.Value;

        var primera = await Partidas().JugarAsync(
            idPartida,
            Joan,
            new JugadaRequest(Guid.NewGuid(), 4, 0));

        Assert.Equal(ResultadoJugada.Aplicada, primera.Resultado);

        await Sesiones().SolicitarSuspensionAsync(
            sesion.Codigo, Joan, true);

        await Sesiones().SolicitarSuspensionAsync(
            sesion.Codigo, Jimena, true);

        var respuesta = await Partidas().JugarAsync(
            idPartida,
            Jimena,
            new JugadaRequest(Guid.NewGuid(), 4, 1));

        Assert.Equal(
            ResultadoJugada.SesionNoDisponible,
            respuesta.Resultado);

        var estado = await Partidas().ObtenerEstadoAsync(
            idPartida, Joan);

        Assert.Equal(EstadosSesion.Suspendida, estado.EstadoSesion);
        Assert.Equal(EstadosPartida.EnCurso, estado.Estado);
        Assert.Equal(1, estado.Version);
        Assert.Equal(2, estado.TurnoPosicion);
        Assert.Equal(1, estado.Tablero[5][3]);
        Assert.Equal(0, estado.Tablero[4][3]);
    }

    [Fact]
    public async Task Suspension_RechazadaPermiteContinuar()
    {
        var sesion = await IniciarAsync();

        await Sesiones().SolicitarSuspensionAsync(
            sesion.Codigo, Joan, true);

        var respuesta = await Sesiones().SolicitarSuspensionAsync(
            sesion.Codigo, Jimena, false);

        Assert.Equal(EstadosSesion.EnCurso, respuesta.Estado);

        Assert.All(respuesta.Participantes,
            p => Assert.False(p.SuspensionConfirmada));

        var jugada = await Partidas().JugarAsync(
            sesion.IdPartidaActual!.Value,
            Joan,
            new JugadaRequest(Guid.NewGuid(), 4, 0));

        Assert.Equal(ResultadoJugada.Aplicada, jugada.Resultado);
    }
}