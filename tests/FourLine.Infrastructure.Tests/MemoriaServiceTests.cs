using System.Text.Json;
using FourLine.Contracts;
using FourLine.Infrastructure.Partidas;
using FourLine.Infrastructure.Partidas.Motores;
using FourLine.Infrastructure.Persistence;
using FourLine.Infrastructure.Sesiones;
using Microsoft.EntityFrameworkCore;
using static FourLine.Infrastructure.Tests.BaseDatosPrueba;

namespace FourLine.Infrastructure.Tests;

/// <summary>
/// HU-08 y HU-09 en el servidor. Baraja fija: 1-2, 3-4, 5-6... son pareja.
/// Joan es la posicion 1 y empieza.
/// </summary>
public class MemoriaServiceTests
{
    private static readonly RegistroMotores Motores = new(
        new MotorCuatroEnLinea(),
        new MotorMemoria(() => [1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8]));

    private readonly DbContextOptions<FourLineDbContext> opciones = CrearOpciones();
    private readonly RelojPrueba reloj = new();

    private PartidaService Servicio() => new(new FourLineDbContext(opciones), Motores, reloj);

    private async Task<Guid> IniciarMemoriaAsync()
    {
        var sesiones = new SesionService(new FourLineDbContext(opciones), Motores);
        var sesion = await sesiones.CrearAsync(Joan, TiposJuego.Memoria);
        await sesiones.UnirseAsync(sesion.Codigo, Jimena);
        await sesiones.ConfirmarAsync(sesion.Codigo, Joan);
        sesion = await sesiones.ConfirmarAsync(sesion.Codigo, Jimena);
        return sesion.IdPartidaActual!.Value;
    }

    private async Task<JugadaResponse> Elegir(Guid partida, Guid jugador, int carta, Guid? idAccion = null)
    {
        int version = (await Servicio().ObtenerEstadoAsync(partida, jugador)).Version;
        return await Servicio().JugarAsync(
            partida, jugador, new JugadaRequest(idAccion ?? Guid.NewGuid(), 0, version, carta));
    }

    [Fact]
    public async Task EstadoPublico_NoRevelaCartasOcultas()
    {
        var partida = await IniciarMemoriaAsync();

        var estado = await Servicio().ObtenerEstadoAsync(partida, Jimena);

        Assert.Equal(TiposJuego.Memoria, estado.Juego);
        Assert.Equal(16, estado.Memoria!.Cartas.Count);
        Assert.All(estado.Memoria.Cartas, c =>
        {
            Assert.Equal(EstadosCarta.Oculta, c.Estado);
            Assert.Null(c.Valor);
        });
    }

    [Fact]
    public async Task RespuestaDeUnaJugada_SoloTraeElValorDeLaCartaElegida()
    {
        var partida = await IniciarMemoriaAsync();

        var r = await Elegir(partida, Joan, 5);

        Assert.Equal(ResultadoJugada.Aplicada, r.Resultado);
        var conValor = Assert.Single(r.Estado!.Memoria!.Cartas, c => c.Valor is not null);
        Assert.Equal(new CartaDto(5, EstadosCarta.Visible, 3, null), conValor);
        Assert.Equal(1, r.Estado.TurnoPosicion);

        // Tampoco viaja la distribucion en otro campo del JSON.
        string json = JsonSerializer.Serialize(r);
        Assert.DoesNotContain("1,1,2,2", json);
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(json, "\"Valor\":[0-9]"));
    }

    [Fact]
    public async Task Coincidencia_SumaParYConservaTurno()
    {
        var partida = await IniciarMemoriaAsync();
        await Elegir(partida, Joan, 1);

        var r = await Elegir(partida, Joan, 2);

        Assert.Equal(1, r.Estado!.Memoria!.ParesJugador1);
        Assert.Equal(1, r.Estado.TurnoPosicion);
        Assert.Null(r.Estado.Memoria.MsParaOcultar);
        Assert.Equal(new CartaDto(1, EstadosCarta.Emparejada, 1, 1), r.Estado.Memoria.Cartas[0]);
    }

    [Fact]
    public async Task Diferentes_SeOcultanSoloCuandoPasaElTiempoYCambiaElTurno()
    {
        var partida = await IniciarMemoriaAsync();
        await Elegir(partida, Joan, 1);
        var r = await Elegir(partida, Joan, 3);

        Assert.Equal(2000, r.Estado!.Memoria!.MsParaOcultar);
        Assert.Equal(2, r.Estado.Memoria.Cartas.Count(c => c.Estado == EstadosCarta.Visible));

        var (antes, cambioAntes) = await Servicio().ResolverAsync(partida, Jimena);
        Assert.False(cambioAntes);
        Assert.Equal(r.Estado.Version, antes.Version);

        reloj.Avanzar(MotorMemoria.TiempoVisible);

        var (despues, cambio) = await Servicio().ResolverAsync(partida, Jimena);
        Assert.True(cambio);
        Assert.Equal(2, despues.TurnoPosicion);
        Assert.All(despues.Memoria!.Cartas, c => Assert.Null(c.Valor));

        // El segundo cliente tambien lo pide: no hay un segundo cambio.
        var (repetido, cambioRepetido) = await Servicio().ResolverAsync(partida, Joan);
        Assert.False(cambioRepetido);
        Assert.Equal(despues.Version, repetido.Version);
        Assert.Equal(2, repetido.TurnoPosicion);
    }

    [Fact]
    public async Task DuranteLaResolucion_SeRechazanSelecciones()
    {
        var partida = await IniciarMemoriaAsync();
        await Elegir(partida, Joan, 1);
        await Elegir(partida, Joan, 3);

        Assert.Equal(ResultadoJugada.Invalida, (await Elegir(partida, Joan, 5)).Resultado);
        Assert.Equal(ResultadoJugada.FueraDeTurno, (await Elegir(partida, Jimena, 5)).Resultado);
    }

    [Fact]
    public async Task SeleccionesInvalidas_NoCambianElEstado()
    {
        var partida = await IniciarMemoriaAsync();
        await Elegir(partida, Joan, 1);
        await Elegir(partida, Joan, 2);
        var antes = (await Elegir(partida, Joan, 3)).Estado!;

        Assert.Equal(ResultadoJugada.Invalida, (await Elegir(partida, Joan, 1)).Resultado);
        Assert.Equal(ResultadoJugada.Invalida, (await Elegir(partida, Joan, 3)).Resultado);
        Assert.Equal(ResultadoJugada.Invalida, (await Elegir(partida, Joan, 99)).Resultado);
        Assert.Equal(ResultadoJugada.FueraDeTurno, (await Elegir(partida, Jimena, 5)).Resultado);

        var despues = await Servicio().ObtenerEstadoAsync(partida, Joan);
        Assert.Equal(antes.Version, despues.Version);
    }

    [Fact]
    public async Task RepetirLaMismaAccion_NoSeleccionaDosVeces()
    {
        var partida = await IniciarMemoriaAsync();
        var idAccion = Guid.NewGuid();
        await Elegir(partida, Joan, 1, idAccion);

        var r = await Elegir(partida, Joan, 1, idAccion);

        Assert.Equal(ResultadoJugada.Repetida, r.Resultado);
        Assert.Equal(1, r.Estado!.Version);
    }

    // ---------- HU-09: resultado ----------

    private async Task<JugadaResponse> TerminarAsync(Guid partida, int paresJoan)
    {
        JugadaResponse r = null!;

        for (int par = 1; par <= paresJoan; par++)
        {
            await Elegir(partida, Joan, par * 2 - 1);
            r = await Elegir(partida, Joan, par * 2);
        }

        if (paresJoan == 8)
            return r;

        await Elegir(partida, Joan, 13);
        await Elegir(partida, Joan, 15);
        reloj.Avanzar(MotorMemoria.TiempoVisible);
        await Servicio().ResolverAsync(partida, Joan);

        for (int par = paresJoan + 1; par <= 8; par++)
        {
            await Elegir(partida, Jimena, par * 2 - 1);
            r = await Elegir(partida, Jimena, par * 2);
        }

        return r;
    }

    [Theory]
    [InlineData(5, 1, "VICTORIA", "DERROTA")]
    [InlineData(3, 2, "DERROTA", "VICTORIA")]
    [InlineData(4, null, "EMPATE", "EMPATE")]
    public async Task UltimoPar_RegistraUnSoloResultadoPorJugador(
        int paresJoan, int? ganador, string resultadoJoan, string resultadoJimena)
    {
        var partida = await IniciarMemoriaAsync();

        var final = (await TerminarAsync(partida, paresJoan)).Estado!;

        Assert.Equal(EstadosPartida.Finalizada, final.Estado);
        Assert.Equal(ganador, final.GanadorPosicion);
        Assert.Equal(ganador is null, final.Empate);
        Assert.Null(final.TurnoPosicion);
        Assert.Equal(paresJoan, final.Memoria!.ParesJugador1);
        Assert.Equal(8 - paresJoan, final.Memoria.ParesJugador2);

        // El rival ve el mismo resultado.
        var rival = await Servicio().ObtenerEstadoAsync(partida, Joan);
        Assert.Equal(final.GanadorPosicion, rival.GanadorPosicion);
        Assert.Equal(final.Empate, rival.Empate);

        using var db = new FourLineDbContext(opciones);
        var resultados = await db.Resultados
            .Where(r => r.IdPartida == partida)
            .ToDictionaryAsync(r => r.IdParticipante, r => r.Resultado1);
        Assert.Equal(2, resultados.Count);
        Assert.Equal(resultadoJoan, resultados[final.Participantes[0].IdParticipante]);
        Assert.Equal(resultadoJimena, resultados[final.Participantes[1].IdParticipante]);
    }

    [Fact]
    public async Task DespuesDelResultado_NoSeAceptanSelecciones()
    {
        var partida = await IniciarMemoriaAsync();
        var final = (await TerminarAsync(partida, 8)).Estado!;

        var r = await Elegir(partida, Jimena, 1);

        Assert.Equal(ResultadoJugada.PartidaFinalizada, r.Resultado);
        Assert.Equal(final.Version, r.Estado!.Version);
    }

    [Fact]
    public async Task Resolver_UnJugadorAjenoNoPuede()
    {
        var partida = await IniciarMemoriaAsync();

        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(
            () => Servicio().ResolverAsync(partida, Tercero));

        Assert.Equal(TipoError.Prohibido, ex.Tipo);
    }

    [Fact]
    public async Task Reanudacion_RecuperaCartasYTurno()
    {
        var partida = await IniciarMemoriaAsync();

        await Elegir(partida, Joan, 1);

        var antes = (await Elegir(partida, Joan, 3)).Estado!;

        SesionService Sesiones() =>
            new(new FourLineDbContext(opciones), Motores);

        await Sesiones().SolicitarSuspensionAsync(
            antes.CodigoSesion, Joan, true);

        await Sesiones().SolicitarSuspensionAsync(
            antes.CodigoSesion, Jimena, true);

        reloj.Avanzar(MotorMemoria.TiempoVisible);

        var primera = await Sesiones().ReanudarAsync(
            antes.CodigoSesion, Joan, true);

        Assert.Equal(EstadosSesion.Suspendida, primera.Estado);

        var segunda = await Sesiones().ReanudarAsync(
            antes.CodigoSesion, Jimena, true);

        Assert.Equal(EstadosSesion.EnCurso, segunda.Estado);

        var recuperada = await Servicio().ObtenerEstadoAsync(
            partida, Joan);

        Assert.Equal(antes.Version, recuperada.Version);
        Assert.Equal(antes.TurnoPosicion, recuperada.TurnoPosicion);

        Assert.Equal(
            antes.Memoria!.Cartas.ToArray(),
            recuperada.Memoria!.Cartas.ToArray());

        var (despues, cambio) =
            await Servicio().ResolverAsync(partida, Jimena);

        Assert.True(cambio);
        Assert.Equal(2, despues.TurnoPosicion);
        Assert.Equal(antes.Version + 1, despues.Version);
    }
    
}
