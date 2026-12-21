using System.Text.RegularExpressions;
using FourLine.Contracts;
using FourLine.Infrastructure.Persistence;
using FourLine.Infrastructure.Sesiones;
using Microsoft.EntityFrameworkCore;
using static FourLine.Infrastructure.Tests.BaseDatosPrueba;

namespace FourLine.Infrastructure.Tests;

public class SesionServiceTests
{
    private readonly DbContextOptions<FourLineDbContext> opciones = CrearOpciones();

    private SesionService Servicio(Func<string>? generador = null)
    {
        var db = new FourLineDbContext(opciones);
        return generador is null ? new SesionService(db) : new SesionService(db, generador);
    }

    // ---------- HU-05: creacion de sesion basica ----------

    [Fact]
    public async Task Crear_GuardaSesionEnEsperaConCreadorYPlazaLibre()
    {
        var sesion = await Servicio().CrearAsync(Joan);

        Assert.Equal(EstadosSesion.EnEspera, sesion.Estado);
        Assert.Single(sesion.Participantes);
        Assert.Equal(Joan, sesion.Participantes[0].IdJugador);
        Assert.Equal(1, sesion.Participantes[0].Posicion);
        Assert.False(sesion.Participantes[0].Confirmado);
        Assert.Equal(1, sesion.PlazasLibres);
        Assert.Null(sesion.IdPartidaActual);
    }

    [Fact]
    public async Task Crear_GeneraCodigoQueCumpleElFormatoDeLaTabla()
    {
        var sesion = await Servicio().CrearAsync(Joan);

        Assert.Matches(new Regex("^[A-Z0-9]{6}$"), sesion.Codigo);
    }

    [Fact]
    public async Task Crear_SiElCodigoYaExisteGeneraOtro()
    {
        var codigos = new Queue<string>(["AAAAAA", "AAAAAA", "BBBBBB"]);

        var primera = await Servicio(codigos.Dequeue).CrearAsync(Joan);
        var segunda = await Servicio(codigos.Dequeue).CrearAsync(Jimena);

        Assert.Equal("AAAAAA", primera.Codigo);
        Assert.Equal("BBBBBB", segunda.Codigo);
    }

    [Fact]
    public async Task Crear_ConJugadorDesconocidoSeRechaza()
    {
        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(
            () => Servicio().CrearAsync(Guid.NewGuid()));

        Assert.Equal(TipoError.Prohibido, ex.Tipo);
    }

    [Fact]
    public async Task Obtener_AceptaElCodigoEnMinusculasYConEspacios()
    {
        var creada = await Servicio(() => "ABC234").CrearAsync(Joan);

        var leida = await Servicio().ObtenerAsync("  abc234 ");

        Assert.Equal(creada.IdSesion, leida.IdSesion);
    }

    // ---------- HU-06: ingreso por codigo y confirmacion ----------

    [Fact]
    public async Task Unirse_ConCodigoValidoOcupaLaSegundaPlaza()
    {
        var creada = await Servicio().CrearAsync(Joan);

        var sesion = await Servicio().UnirseAsync(creada.Codigo, Jimena);

        Assert.Equal(EstadosSesion.Lista, sesion.Estado);
        Assert.Equal(2, sesion.Participantes.Count);
        Assert.Equal(Jimena, sesion.Participantes[1].IdJugador);
        Assert.Equal(2, sesion.Participantes[1].Posicion);
        Assert.Equal("Jimena-Test", sesion.Participantes[1].NombreUsuario);
    }

    [Fact]
    public async Task Unirse_RepetidoPorElMismoJugadorNoCreaOtraPlaza()
    {
        var creada = await Servicio().CrearAsync(Joan);

        await Servicio().UnirseAsync(creada.Codigo, Jimena);
        var sesion = await Servicio().UnirseAsync(creada.Codigo, Jimena);

        Assert.Equal(2, sesion.Participantes.Count);
    }

    [Fact]
    public async Task Unirse_ElCreadorNoOcupaDosPlazas()
    {
        var creada = await Servicio().CrearAsync(Joan);

        var sesion = await Servicio().UnirseAsync(creada.Codigo, Joan);

        Assert.Single(sesion.Participantes);
        Assert.Equal(EstadosSesion.EnEspera, sesion.Estado);
    }

    [Fact]
    public async Task Unirse_NoAdmiteUnTercerJugador()
    {
        var creada = await Servicio().CrearAsync(Joan);
        await Servicio().UnirseAsync(creada.Codigo, Jimena);

        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(
            () => Servicio().UnirseAsync(creada.Codigo, Tercero));

        Assert.Equal(TipoError.Conflicto, ex.Tipo);
        Assert.Equal(2, (await Servicio().ObtenerAsync(creada.Codigo)).Participantes.Count);
    }

    [Fact]
    public async Task Unirse_ConCodigoInexistenteDevuelveNoEncontrado()
    {
        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(
            () => Servicio().UnirseAsync("ZZZZZZ", Jimena));

        Assert.Equal(TipoError.NoEncontrado, ex.Tipo);
    }

    [Fact]
    public async Task Confirmar_ConUnSoloJugadorNoIniciaLaSesion()
    {
        var creada = await Servicio().CrearAsync(Joan);

        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(
            () => Servicio().ConfirmarAsync(creada.Codigo, Joan));

        Assert.Equal("faltan_jugadores", ex.Codigo);
    }

    [Fact]
    public async Task Confirmar_SoloUnoNoIniciaLaPartida()
    {
        var creada = await Servicio().CrearAsync(Joan);
        await Servicio().UnirseAsync(creada.Codigo, Jimena);

        var sesion = await Servicio().ConfirmarAsync(creada.Codigo, Joan);

        Assert.Equal(EstadosSesion.Lista, sesion.Estado);
        Assert.True(sesion.Participantes[0].Confirmado);
        Assert.False(sesion.Participantes[1].Confirmado);
        Assert.Null(sesion.IdPartidaActual);
    }

    [Fact]
    public async Task Confirmar_AmbosIniciaLaPrimeraPartidaConEstadoInicialValido()
    {
        var creada = await Servicio().CrearAsync(Joan);
        await Servicio().UnirseAsync(creada.Codigo, Jimena);
        await Servicio().ConfirmarAsync(creada.Codigo, Joan);

        var sesion = await Servicio().ConfirmarAsync(creada.Codigo, Jimena);

        Assert.Equal(EstadosSesion.EnCurso, sesion.Estado);
        Assert.NotNull(sesion.IdPartidaActual);

        using var db = new FourLineDbContext(opciones);
        var partida = await db.Partida.SingleAsync();
        var estado = await db.EstadoPartida.SingleAsync();
        var creador = await db.Participantes.SingleAsync(p => p.Posicion == 1);

        Assert.Equal(1, partida.NumeroPartida);
        Assert.Equal(EstadosPartida.EnCurso, partida.Estado);
        Assert.Equal(0, estado.Version);
        Assert.Equal(creador.IdParticipante, estado.IdParticipanteTurno);
        Assert.All(
            Partidas.TableroJson.Leer(estado.Tablero),
            fila => Assert.All(fila, celda => Assert.Equal(0, celda)));
    }

    [Fact]
    public async Task Confirmar_DosVecesNoCreaOtraPartida()
    {
        var creada = await Servicio().CrearAsync(Joan);
        await Servicio().UnirseAsync(creada.Codigo, Jimena);
        await Servicio().ConfirmarAsync(creada.Codigo, Joan);
        await Servicio().ConfirmarAsync(creada.Codigo, Jimena);

        await Servicio().ConfirmarAsync(creada.Codigo, Jimena);

        using var db = new FourLineDbContext(opciones);
        Assert.Equal(1, await db.Partida.CountAsync());
    }

    [Fact]
    public async Task Confirmar_UnJugadorAjenoSeRechaza()
    {
        var creada = await Servicio().CrearAsync(Joan);
        await Servicio().UnirseAsync(creada.Codigo, Jimena);

        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(
            () => Servicio().ConfirmarAsync(creada.Codigo, Tercero));

        Assert.Equal(TipoError.Prohibido, ex.Tipo);
    }

    [Fact]
    public async Task Unirse_DespuesDeIniciarSeRechaza()
    {
        var creada = await Servicio().CrearAsync(Joan);
        await Servicio().UnirseAsync(creada.Codigo, Jimena);
        await Servicio().ConfirmarAsync(creada.Codigo, Joan);
        await Servicio().ConfirmarAsync(creada.Codigo, Jimena);

        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(
            () => Servicio().UnirseAsync(creada.Codigo, Tercero));

        Assert.Equal(TipoError.Conflicto, ex.Tipo);
    }
}
