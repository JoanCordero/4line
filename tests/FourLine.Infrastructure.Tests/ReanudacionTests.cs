using FourLine.Contracts;
using FourLine.Infrastructure.Partidas;
using FourLine.Infrastructure.Persistence;
using FourLine.Infrastructure.Sesiones;
using Microsoft.EntityFrameworkCore;
using static FourLine.Infrastructure.Tests.BaseDatosPrueba;

namespace FourLine.Infrastructure.Tests;

public class ReanudacionTests
{
    private readonly DbContextOptions<FourLineDbContext> opciones =
        CrearOpciones();

    private SesionService Sesiones() =>
        new(new FourLineDbContext(opciones));

    private PartidaService Partidas() =>
        new(new FourLineDbContext(opciones));

    private async Task<SesionDto> IniciarYSuspenderAsync()
    {
        var sesion = await Sesiones().CrearAsync(Joan);

        await Sesiones().UnirseAsync(sesion.Codigo, Jimena);

        await Sesiones().CambiarPlanAsync(
            sesion.Codigo,
            Joan,
            new PlanRequest([
                new BloquePlanDto(TiposJuego.CuatroEnLinea, 1),
                new BloquePlanDto(TiposJuego.Memoria, 1)
            ]));

        await Sesiones().ConfirmarAsync(sesion.Codigo, Joan);

        sesion = await Sesiones().ConfirmarAsync(
            sesion.Codigo, Jimena);

        var jugada = await Partidas().JugarAsync(
            sesion.IdPartidaActual!.Value,
            Joan,
            new JugadaRequest(Guid.NewGuid(), 4, 0));

        Assert.Equal(
            ResultadoJugada.Aplicada, jugada.Resultado);

        await Sesiones().SolicitarSuspensionAsync(
            sesion.Codigo, Joan, true);

        return await Sesiones().SolicitarSuspensionAsync(
            sesion.Codigo, Jimena, true);
    }

    [Fact]
    public async Task Reanudar_RequiereAmbosYConservaProgreso()
    {
        var sesion = await IniciarYSuspenderAsync();

        var idPartida = sesion.IdPartidaActual!.Value;

        var antes = await Partidas().ObtenerEstadoAsync(
            idPartida, Joan);

        var primera = await Sesiones().ReanudarAsync(
            sesion.Codigo, Joan, true);

        Assert.Equal(EstadosSesion.Suspendida, primera.Estado);

        var repetida = await Sesiones().ReanudarAsync(
            sesion.Codigo, Joan, true);

        Assert.Equal(EstadosSesion.Suspendida, repetida.Estado);

        var segunda = await Sesiones().ReanudarAsync(
            sesion.Codigo, Jimena, true);

        Assert.Equal(EstadosSesion.EnCurso, segunda.Estado);
        Assert.Equal(idPartida, segunda.IdPartidaActual);

        var despues = await Partidas().ObtenerEstadoAsync(
            idPartida, Jimena);

        Assert.Equal(antes.Version, despues.Version);
        Assert.Equal(antes.TurnoPosicion, despues.TurnoPosicion);
        Assert.Equal(antes.PartidasPendientes,
            despues.PartidasPendientes);

        Assert.Equal(
            antes.Tablero.SelectMany(f => f),
            despues.Tablero.SelectMany(f => f));

        Assert.All(segunda.Participantes, p =>
        {
            Assert.False(p.SuspensionConfirmada);
            Assert.False(p.ReanudacionConfirmada);
        });

        var jugada = await Partidas().JugarAsync(
            idPartida,
            Jimena,
            new JugadaRequest(
                Guid.NewGuid(), 4, despues.Version));

        Assert.Equal(ResultadoJugada.Aplicada, jugada.Resultado);
        Assert.Equal(2, jugada.Estado!.Version);
    }

    [Fact]
    public async Task Reanudar_RechazoMantieneSesionSuspendida()
    {
        var sesion = await IniciarYSuspenderAsync();

        await Sesiones().ReanudarAsync(
            sesion.Codigo, Joan, true);

        var respuesta = await Sesiones().ReanudarAsync(
            sesion.Codigo, Jimena, false);

        Assert.Equal(EstadosSesion.Suspendida, respuesta.Estado);

        Assert.All(respuesta.Participantes,
            p => Assert.False(p.ReanudacionConfirmada));
    }

    [Fact]
    public async Task JugadorAjeno_NoPuedeConsultarNiReanudar()
    {
        var sesion = await IniciarYSuspenderAsync();

        var consulta = await Assert.ThrowsAsync<ReglaNegocioException>(
            () => Sesiones().ObtenerParaJugadorAsync(
                sesion.Codigo, Tercero));

        Assert.Equal(TipoError.Prohibido, consulta.Tipo);

        var reanudacion = await Assert.ThrowsAsync<ReglaNegocioException>(
            () => Sesiones().ReanudarAsync(
                sesion.Codigo, Tercero, true));

        Assert.Equal(TipoError.Prohibido, reanudacion.Tipo);
    }

    [Fact]
    public async Task MisSesiones_SoloDevuelveSesionesPropias()
    {
        var sesion = await IniciarYSuspenderAsync();

        var sesionAjena = await Sesiones().CrearAsync(Tercero);

        var resultado = await Sesiones()
            .ListarNoFinalizadasAsync(Joan);

        var recuperada = Assert.Single(resultado);

        Assert.Equal(sesion.IdSesion, recuperada.IdSesion);
        Assert.Equal(EstadosSesion.Suspendida, recuperada.Estado);

        Assert.DoesNotContain(resultado,
            s => s.IdSesion == sesionAjena.IdSesion);
    }
}