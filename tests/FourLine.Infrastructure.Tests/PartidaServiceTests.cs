using FourLine.Contracts;
using FourLine.Infrastructure.Partidas;
using FourLine.Infrastructure.Persistence;
using FourLine.Infrastructure.Sesiones;
using Microsoft.EntityFrameworkCore;
using static FourLine.Infrastructure.Tests.BaseDatosPrueba;

namespace FourLine.Infrastructure.Tests;

/// <summary>
/// HU-04: validacion y sincronizacion en linea.
/// Joan es el creador (posicion 1, empieza); Jimena es la posicion 2.
/// </summary>
public class PartidaServiceTests
{
    private readonly DbContextOptions<FourLineDbContext> opciones = CrearOpciones();

    private PartidaService Servicio() => new(new FourLineDbContext(opciones));

    private async Task<Guid> IniciarPartidaAsync()
    {
        var sesiones = new SesionService(new FourLineDbContext(opciones));
        var sesion = await sesiones.CrearAsync(Joan);
        await sesiones.UnirseAsync(sesion.Codigo, Jimena);
        await sesiones.ConfirmarAsync(sesion.Codigo, Joan);
        sesion = await sesiones.ConfirmarAsync(sesion.Codigo, Jimena);
        return sesion.IdPartidaActual!.Value;
    }

    private Task<JugadaResponse> Jugar(Guid partida, Guid jugador, int columna, int version, Guid? idAccion = null)
    {
        return Servicio().JugarAsync(
            partida,
            jugador,
            new JugadaRequest(idAccion ?? Guid.NewGuid(), columna, version));
    }

    private async Task<int> ContarJugadasAsync()
    {
        using var db = new FourLineDbContext(opciones);
        return await db.Jugada.CountAsync();
    }

    [Fact]
    public async Task ObtenerEstado_DevuelveTableroVacioYTurnoDelCreador()
    {
        var partida = await IniciarPartidaAsync();

        var estado = await Servicio().ObtenerEstadoAsync(partida, Jimena);

        Assert.Equal(0, estado.Version);
        Assert.Equal(1, estado.TurnoPosicion);
        Assert.Equal(EstadosPartida.EnCurso, estado.Estado);
        Assert.Equal(2, estado.Participantes.Count);
        Assert.Null(estado.UltimaJugada);
    }

    [Fact]
    public async Task ObtenerEstado_UnJugadorAjenoNoPuedeConsultar()
    {
        var partida = await IniciarPartidaAsync();

        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(
            () => Servicio().ObtenerEstadoAsync(partida, Tercero));

        Assert.Equal(TipoError.Prohibido, ex.Tipo);
    }

    [Fact]
    public async Task Jugar_JugadaValidaSeAplicaYPasaElTurno()
    {
        var partida = await IniciarPartidaAsync();

        var r = await Jugar(partida, Joan, columna: 4, version: 0);

        Assert.Equal(ResultadoJugada.Aplicada, r.Resultado);
        Assert.Equal(1, r.Estado!.Version);
        Assert.Equal(2, r.Estado.TurnoPosicion);
        Assert.Equal(1, r.Estado.Tablero[5][3]);
        Assert.Equal(new UltimaJugadaDto(1, 1, 4, 6), r.Estado.UltimaJugada);
        Assert.Equal(1, await ContarJugadasAsync());
    }

    [Fact]
    public async Task Jugar_RepetirLaMismaAccionNoDuplicaElMovimiento()
    {
        var partida = await IniciarPartidaAsync();
        var idAccion = Guid.NewGuid();

        var primera = await Jugar(partida, Joan, 4, 0, idAccion);
        var reintento = await Jugar(partida, Joan, 4, 0, idAccion);

        Assert.Equal(ResultadoJugada.Aplicada, primera.Resultado);
        Assert.Equal(ResultadoJugada.Repetida, reintento.Resultado);
        Assert.Equal(1, reintento.Estado!.Version);
        Assert.Equal(1, reintento.Estado.Tablero[5][3]);
        Assert.Equal(0, reintento.Estado.Tablero[4][3]);
        Assert.Equal(1, await ContarJugadasAsync());
    }

    [Fact]
    public async Task Jugar_FueraDeTurnoNoModificaElEstado()
    {
        var partida = await IniciarPartidaAsync();

        var r = await Jugar(partida, Jimena, 4, 0);

        Assert.Equal(ResultadoJugada.FueraDeTurno, r.Resultado);
        Assert.Equal(0, r.Estado!.Version);
        Assert.Equal(0, await ContarJugadasAsync());
    }

    [Fact]
    public async Task Jugar_DesdeUnaVersionViejaDevuelveElEstadoVigente()
    {
        var partida = await IniciarPartidaAsync();
        await Jugar(partida, Joan, 4, 0);

        // Jimena todavia veia la version 0.
        var r = await Jugar(partida, Jimena, 4, 0);

        Assert.Equal(ResultadoJugada.EstadoDesactualizado, r.Resultado);
        Assert.Equal(1, r.Estado!.Version);
        Assert.Equal(1, r.Estado.Tablero[5][3]);
        Assert.Equal(1, await ContarJugadasAsync());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public async Task Jugar_ColumnaInexistenteSeRechaza(int columna)
    {
        var partida = await IniciarPartidaAsync();

        var r = await Jugar(partida, Joan, columna, 0);

        Assert.Equal(ResultadoJugada.Invalida, r.Resultado);
        Assert.Equal(0, r.Estado!.Version);
    }

    [Fact]
    public async Task Jugar_ColumnaLlenaSeRechaza()
    {
        var partida = await IniciarPartidaAsync();
        int version = 0;

        // Llenar la columna 1 alternando jugadores sin formar cuatro.
        for (int i = 0; i < 6; i++)
        {
            var jugador = i % 2 == 0 ? Joan : Jimena;
            var r = await Jugar(partida, jugador, 1, version);
            Assert.Equal(ResultadoJugada.Aplicada, r.Resultado);
            version = r.Estado!.Version;
        }

        var llena = await Jugar(partida, Joan, 1, version);

        Assert.Equal(ResultadoJugada.Invalida, llena.Resultado);
        Assert.Equal(version, llena.Estado!.Version);
    }

    [Fact]
    public async Task Jugar_UnJugadorAjenoSeRechaza()
    {
        var partida = await IniciarPartidaAsync();

        var r = await Jugar(partida, Tercero, 4, 0);

        Assert.Equal(ResultadoJugada.NoParticipante, r.Resultado);
        Assert.Equal(0, await ContarJugadasAsync());
    }

    [Fact]
    public async Task Jugar_UnIdAccionUsadoEnOtraJugadaNoSeReutiliza()
    {
        var partida = await IniciarPartidaAsync();
        var idAccion = Guid.NewGuid();
        await Jugar(partida, Joan, 4, 0, idAccion);

        var r = await Jugar(partida, Jimena, 5, 1, idAccion);

        Assert.Equal(ResultadoJugada.Invalida, r.Resultado);
        Assert.Equal(1, await ContarJugadasAsync());
    }

    [Fact]
    public async Task Jugar_VictoriaFinalizaPartidaYRegistraResultados()
    {
        var partida = await IniciarPartidaAsync();
        int version = 0;

        // Joan: columna 1 cuatro veces. Jimena: columna 2.
        int[] columnas = [1, 2, 1, 2, 1, 2, 1];
        JugadaResponse? ultima = null;

        for (int i = 0; i < columnas.Length; i++)
        {
            var jugador = i % 2 == 0 ? Joan : Jimena;
            ultima = await Jugar(partida, jugador, columnas[i], version);
            Assert.Equal(ResultadoJugada.Aplicada, ultima.Resultado);
            version = ultima.Estado!.Version;
        }

        Assert.Equal(EstadosPartida.Finalizada, ultima!.Estado!.Estado);
        Assert.Equal(1, ultima.Estado.GanadorPosicion);
        Assert.False(ultima.Estado.Empate);
        Assert.Null(ultima.Estado.TurnoPosicion);

        using (var db = new FourLineDbContext(opciones))
        {
            var resultados = await db.Resultados
                .Include(r => r.Participante)
                .ToListAsync();

            Assert.Equal("VICTORIA", resultados.Single(r => r.Participante.IdJugador == Joan).Resultado1);
            Assert.Equal("DERROTA", resultados.Single(r => r.Participante.IdJugador == Jimena).Resultado1);
            Assert.Equal(EstadosSesion.Finalizada, (await db.Sesions.SingleAsync()).Estado);
        }

        // CA-02.3: no se aceptan mas jugadas.
        var despues = await Jugar(partida, Jimena, 3, version);
        Assert.Equal(ResultadoJugada.PartidaFinalizada, despues.Resultado);
        Assert.Equal(7, await ContarJugadasAsync());
    }

    [Fact]
    public async Task Jugar_AmbosJugadoresVenElMismoEstadoConfirmado()
    {
        var partida = await IniciarPartidaAsync();
        await Jugar(partida, Joan, 4, 0);
        await Jugar(partida, Jimena, 4, 1);

        var deJoan = await Servicio().ObtenerEstadoAsync(partida, Joan);
        var deJimena = await Servicio().ObtenerEstadoAsync(partida, Jimena);

        Assert.Equal(deJoan.Version, deJimena.Version);
        Assert.Equal(deJoan.TurnoPosicion, deJimena.TurnoPosicion);
        Assert.Equal(deJoan.Tablero, deJimena.Tablero);
        Assert.Equal(2, deJoan.Tablero[4][3]);
    }

    [Fact]
public async Task Jugar_ConPartidasPendientes_NoFinalizaSesion()
{
    var sesiones = new SesionService(
        new FourLineDbContext(opciones));

    var sesion = await sesiones.CrearAsync(Joan);

    await sesiones.UnirseAsync(sesion.Codigo, Jimena);

    await sesiones.CambiarPlanAsync(
        sesion.Codigo,
        Joan,
        new PlanRequest([
            new BloquePlanDto(TiposJuego.CuatroEnLinea, 1),
            new BloquePlanDto(TiposJuego.Memoria, 1)
        ]));

    await sesiones.ConfirmarAsync(sesion.Codigo, Joan);

    sesion = await sesiones.ConfirmarAsync(
        sesion.Codigo, Jimena);

    var partida = sesion.IdPartidaActual!.Value;

    int[] columnas = [1, 2, 1, 2, 1, 2, 1];

    for (int i = 0; i < columnas.Length; i++)
    {
        var jugador = i % 2 == 0 ? Joan : Jimena;

        var respuesta = await Jugar(
            partida, jugador, columnas[i], i);

        Assert.Equal(
            ResultadoJugada.Aplicada,
            respuesta.Resultado);
    }

    using var db = new FourLineDbContext(opciones);

    Assert.Equal(
        EstadosSesion.EnCurso,
        (await db.Sesions.SingleAsync()).Estado);

    Assert.Equal(1, await db.Partida.CountAsync(
        p => p.Estado == EstadosPartida.Finalizada));

    Assert.Equal(1, await db.Partida.CountAsync(
        p => p.Estado == EstadosPartida.Pendiente));
    }

    [Fact]
public async Task ContinuarPartida_IniciaSiguienteJuego()
{
    var sesiones = new SesionService(
        new FourLineDbContext(opciones));

    var sesion = await sesiones.CrearAsync(Joan);

    await sesiones.UnirseAsync(sesion.Codigo, Jimena);

    await sesiones.CambiarPlanAsync(
        sesion.Codigo,
        Joan,
        new PlanRequest([
            new BloquePlanDto(TiposJuego.CuatroEnLinea, 1),
            new BloquePlanDto(TiposJuego.Memoria, 1)
        ]));

    await sesiones.ConfirmarAsync(sesion.Codigo, Joan);

    sesion = await sesiones.ConfirmarAsync(
        sesion.Codigo, Jimena);

    var primeraPartida = sesion.IdPartidaActual!.Value;

    int[] columnas = [1, 2, 1, 2, 1, 2, 1];

    for (int i = 0; i < columnas.Length; i++)
    {
        var jugador = i % 2 == 0 ? Joan : Jimena;

        var respuesta = await Jugar(
            primeraPartida, jugador, columnas[i], i);

        Assert.Equal(
            ResultadoJugada.Aplicada,
            respuesta.Resultado);
    }

    var servicioContinuidad = new SesionService(
        new FourLineDbContext(opciones));

    var actualizada = await servicioContinuidad
        .ContinuarPartidaAsync(
            sesion.Codigo, Joan, primeraPartida);

    Assert.Equal(
        EstadosSesion.EnCurso, actualizada.Estado);

    Assert.NotEqual(
        primeraPartida, actualizada.IdPartidaActual);

    var estado = await Servicio().ObtenerEstadoAsync(
        actualizada.IdPartidaActual!.Value, Jimena);

    Assert.Equal(2, estado.NumeroPartida);
    Assert.Equal(TiposJuego.Memoria, estado.Juego);
    Assert.Equal(2, estado.TurnoPosicion);
    Assert.Equal(0, estado.Version);
    Assert.NotNull(estado.Memoria);
}
}
