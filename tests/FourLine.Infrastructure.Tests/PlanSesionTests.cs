using FourLine.Contracts;
using FourLine.Infrastructure.Persistence;
using FourLine.Infrastructure.Sesiones;
using Microsoft.EntityFrameworkCore;
using static FourLine.Infrastructure.Tests.BaseDatosPrueba;

namespace FourLine.Infrastructure.Tests;

/// <summary>HU-10: configuracion de multiples partidas.</summary>
public class PlanSesionTests
{
    private readonly DbContextOptions<FourLineDbContext> opciones = CrearOpciones();

    private SesionService Servicio() => new(new FourLineDbContext(opciones));

    private static PlanRequest Plan(params (string Juego, decimal Cantidad)[] bloques) =>
        new(bloques.Select(b => new BloquePlanDto(b.Juego, b.Cantidad)).ToList());

    private static readonly PlanRequest Mixto = Plan(
        (TiposJuego.Memoria, 2),
        (TiposJuego.CuatroEnLinea, 1));

    private async Task<string> CrearSalaConDosAsync()
    {
        var sesion = await Servicio().CrearAsync(Joan);
        await Servicio().UnirseAsync(sesion.Codigo, Jimena);
        return sesion.Codigo;
    }

    private static string[] Juegos(SesionDto sesion) => sesion.Plan!.Select(p => p.Juego).ToArray();

    [Fact]
    public async Task SalaNueva_TieneUnaPartidaDeCuatroEnLinea()
    {
        var sesion = await Servicio().CrearAsync(Joan);

        Assert.Equal([TiposJuego.CuatroEnLinea], Juegos(sesion));
        Assert.Equal(1, sesion.CantidadPartidas);
        Assert.Null(sesion.IdPartidaActual);
    }

    [Fact]
    public async Task SalaDeMemoria_ElPlanEmpiezaConMemoria()
    {
        var sesion = await Servicio().CrearAsync(Joan, TiposJuego.Memoria);

        Assert.Equal([TiposJuego.Memoria], Juegos(sesion));
    }

    [Fact]
    public async Task CambiarPlan_AmbosVenLasPartidasEnOrden()
    {
        var codigo = await CrearSalaConDosAsync();

        await Servicio().CambiarPlanAsync(codigo, Joan, Mixto);

        var sesion = await Servicio().ObtenerAsync(codigo);
        Assert.Equal([TiposJuego.Memoria, TiposJuego.Memoria, TiposJuego.CuatroEnLinea], Juegos(sesion));
        Assert.Equal([1, 2, 3], sesion.Plan!.Select(p => p.Numero));
        Assert.Equal(3, sesion.CantidadPartidas);
        Assert.Equal("Memoria y Cuatro en Línea", sesion.Juego);
    }

    [Fact]
    public async Task CambiarPlan_InvalidaConfirmacionesPrevias()
    {
        var codigo = await CrearSalaConDosAsync();
        await Servicio().ConfirmarAsync(codigo, Jimena);

        var sesion = await Servicio().CambiarPlanAsync(codigo, Joan, Mixto);

        Assert.All(sesion.Participantes, p => Assert.False(p.Confirmado));
        Assert.Equal(EstadosSesion.Lista, sesion.Estado);
    }

    [Fact]
    public async Task Confirmar_UnPlanQueYaCambioSeRechaza()
    {
        var codigo = await CrearSalaConDosAsync();
        var visto = (await Servicio().ObtenerAsync(codigo)).IdPlan;
        var nuevo = await Servicio().CambiarPlanAsync(codigo, Joan, Mixto);

        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(
            () => Servicio().ConfirmarAsync(codigo, Jimena, visto));

        Assert.Equal("plan_cambiado", ex.Codigo);
        var sesion = await Servicio().ConfirmarAsync(codigo, Jimena, nuevo.IdPlan);
        Assert.True(sesion.Participantes[1].Confirmado);
    }

    public static TheoryData<PlanRequest> PlanesInvalidos => new()
    {
        Plan(),
        Plan((TiposJuego.Memoria, 0)),
        Plan((TiposJuego.Memoria, -1)),
        Plan((TiposJuego.Memoria, 1.5m)),
        Plan((TiposJuego.Memoria, 21)),
        Plan((TiposJuego.Memoria, 15), (TiposJuego.CuatroEnLinea, 15)),
        Plan((TiposJuego.Memoria, decimal.MaxValue), (TiposJuego.Memoria, decimal.MaxValue)),
        Plan((TiposJuego.Memoria, 1), ("DAMAS", 1)),
        new PlanRequest([new BloquePlanDto(TiposJuego.Memoria, 1, new Dictionary<string, int> { ["columnas"] = 7 })]),
        new PlanRequest([new BloquePlanDto(TiposJuego.CuatroEnLinea, 1, new Dictionary<string, int> { ["pares"] = 8 })])
    };

    [Theory]
    [MemberData(nameof(PlanesInvalidos))]
    public async Task PlanInvalido_SeRechazaSinAlterarElUltimoValido(PlanRequest invalido)
    {
        var codigo = await CrearSalaConDosAsync();
        var valido = await Servicio().CambiarPlanAsync(codigo, Joan, Mixto);
        await Servicio().ConfirmarAsync(codigo, Jimena);

        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(
            () => Servicio().CambiarPlanAsync(codigo, Joan, invalido));

        Assert.Equal(TipoError.Invalido, ex.Tipo);
        var sesion = await Servicio().ObtenerAsync(codigo);
        Assert.Equal(valido.Plan, sesion.Plan);
        Assert.True(sesion.Participantes[1].Confirmado);
    }

    [Fact]
    public async Task ParametrosDelJuego_SeAceptanYSeGuardan()
    {
        var codigo = await CrearSalaConDosAsync();

        await Servicio().CambiarPlanAsync(codigo, Joan, new PlanRequest(
            [new BloquePlanDto(TiposJuego.Memoria, 1, new Dictionary<string, int> { ["filas"] = 4 })]));

        using var db = new FourLineDbContext(opciones);
        Assert.Equal("""{"filas":4,"columnas":4}""", (await db.Partida.SingleAsync()).Configuracion);
    }

    [Fact]
    public async Task SoloElCreadorPuedeCambiarElPlan()
    {
        var codigo = await CrearSalaConDosAsync();

        foreach (var jugador in new[] { Jimena, Tercero })
        {
            var ex = await Assert.ThrowsAsync<ReglaNegocioException>(
                () => Servicio().CambiarPlanAsync(codigo, jugador, Mixto));
            Assert.Equal(TipoError.Prohibido, ex.Tipo);
        }
    }

    [Fact]
    public async Task AlConfirmarAmbos_IniciaLaPrimeraDelPlanYYaNoSePuedeCambiar()
    {
        var codigo = await CrearSalaConDosAsync();
        await Servicio().CambiarPlanAsync(codigo, Joan, Mixto);
        await Servicio().ConfirmarAsync(codigo, Joan);

        var sesion = await Servicio().ConfirmarAsync(codigo, Jimena);

        Assert.Equal(EstadosSesion.EnCurso, sesion.Estado);
        Assert.Equal(sesion.Plan![0].IdPartida, sesion.IdPartidaActual);
        Assert.Equal(
            [EstadosPartida.EnCurso, EstadosPartida.Pendiente, EstadosPartida.Pendiente],
            sesion.Plan.Select(p => p.Estado));

        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(
            () => Servicio().CambiarPlanAsync(codigo, Joan, Mixto));
        Assert.Equal("sesion_iniciada", ex.Codigo);
    }

    [Fact]
    public async Task SalaAnterior_SinPlanGuardadoIniciaCuatroEnLinea()
    {
        var codigo = await CrearSalaConDosAsync();
        using (var db = new FourLineDbContext(opciones))
        {
            db.Partida.RemoveRange(db.Partida);
            await db.SaveChangesAsync();
        }

        await Servicio().ConfirmarAsync(codigo, Joan);
        var sesion = await Servicio().ConfirmarAsync(codigo, Jimena);

        Assert.Equal([TiposJuego.CuatroEnLinea], Juegos(sesion));
        Assert.NotNull(sesion.IdPartidaActual);
    }
}
