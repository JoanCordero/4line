using System.Text.Json;
using FourLine.Contracts;
using FourLine.Infrastructure.Partidas;
using FourLine.Infrastructure.Persistence;
using FourLine.Infrastructure.Sesiones;
using Microsoft.EntityFrameworkCore;
using static FourLine.Infrastructure.Tests.BaseDatosPrueba;

namespace FourLine.Infrastructure.Tests;

/// <summary>HU-07: configuracion e inicio de Memoria.</summary>
public class InicioMemoriaTests
{
    private readonly DbContextOptions<FourLineDbContext> opciones = CrearOpciones();

    private SesionService Sesiones() => new(new FourLineDbContext(opciones));

    private PartidaService Partidas() => new(new FourLineDbContext(opciones));

    private async Task<Guid> IniciarAsync(string juego = TiposJuego.Memoria)
    {
        var sesion = await Sesiones().CrearAsync(Joan, juego);
        await Sesiones().UnirseAsync(sesion.Codigo, Jimena);
        await Sesiones().ConfirmarAsync(sesion.Codigo, Joan);
        sesion = await Sesiones().ConfirmarAsync(sesion.Codigo, Jimena);
        return sesion.IdPartidaActual!.Value;
    }

    [Fact]
    public async Task CrearSala_GuardaElJuegoElegidoSinIniciarlo()
    {
        var sesion = await Sesiones().CrearAsync(Joan, TiposJuego.Memoria);

        Assert.Equal("Memoria", sesion.Juego);
        Assert.Null(sesion.IdPartidaActual);

        using var db = new FourLineDbContext(opciones);
        var partida = await db.Partida.SingleAsync();
        Assert.Equal(EstadosPartida.Pendiente, partida.Estado);
        Assert.Equal("""{"filas":4,"columnas":4}""", partida.Configuracion);
        Assert.Empty(db.EstadoPartida);
    }

    [Fact]
    public async Task CrearSala_SinElegirJuegoUsaCuatroEnLinea()
    {
        var sesion = await Sesiones().CrearAsync(Joan);

        Assert.Equal("Cuatro en Línea", sesion.Juego);
    }

    [Fact]
    public async Task CrearSala_ConUnJuegoDesconocidoSeRechaza()
    {
        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(
            () => Sesiones().CrearAsync(Joan, "DAMAS"));

        Assert.Equal(TipoError.Invalido, ex.Tipo);

        using var db = new FourLineDbContext(opciones);
        Assert.Empty(db.Sesions);
    }

    [Fact]
    public async Task Iniciar_GuardaOchoParesYAmbosVenLasMismasCartasOcultas()
    {
        var partida = await IniciarAsync();

        var joan = await Partidas().ObtenerEstadoAsync(partida, Joan);
        var jimena = await Partidas().ObtenerEstadoAsync(partida, Jimena);

        Assert.Equal(TiposJuego.Memoria, joan.Juego);
        Assert.Equal(16, joan.Memoria!.Cartas.Count);
        Assert.Equal(joan.Memoria.Cartas, jimena.Memoria!.Cartas);
        Assert.Equal(1, joan.TurnoPosicion);

        // La distribucion queda guardada en el servidor.
        using var db = new FourLineDbContext(opciones);
        var tablero = JsonDocument.Parse((await db.EstadoPartida.SingleAsync()).Tablero).RootElement;
        var cartas = tablero.GetProperty("cartas").EnumerateArray().Select(c => c.GetInt32()).ToList();
        Assert.Equal(16, cartas.Count);
        Assert.All(cartas.GroupBy(c => c), par => Assert.Equal(2, par.Count()));
    }

    [Fact]
    public async Task RespuestaPublica_NoRevelaLasCartasOcultas()
    {
        var partida = await IniciarAsync();

        var estado = await Partidas().ObtenerEstadoAsync(partida, Jimena);

        Assert.All(estado.Memoria!.Cartas, c =>
        {
            Assert.Equal(EstadosCarta.Oculta, c.Estado);
            Assert.Null(c.Valor);
            Assert.Null(c.Jugador);
        });

        // Tampoco viajan en otro campo de la respuesta.
        string json = JsonSerializer.Serialize(estado);
        Assert.DoesNotContain("cartas\":[", json);
        Assert.DoesNotContain("duenos", json);
    }

    [Fact]
    public async Task CuatroEnLinea_SigueIniciandoIgual()
    {
        var partida = await IniciarAsync(TiposJuego.CuatroEnLinea);

        var estado = await Partidas().ObtenerEstadoAsync(partida, Joan);

        Assert.Null(estado.Memoria);
        Assert.Equal(6, estado.Tablero.Length);
        Assert.All(estado.Tablero, fila => Assert.All(fila, celda => Assert.Equal(0, celda)));
    }

    [Fact]
    public async Task SalaAnteriorAHU07_SinPartidaGuardadaIniciaCuatroEnLinea()
    {
        var sesion = await Sesiones().CrearAsync(Joan);
        await Sesiones().UnirseAsync(sesion.Codigo, Jimena);

        using (var db = new FourLineDbContext(opciones))
        {
            db.Partida.RemoveRange(db.Partida);
            await db.SaveChangesAsync();
        }

        await Sesiones().ConfirmarAsync(sesion.Codigo, Joan);
        sesion = await Sesiones().ConfirmarAsync(sesion.Codigo, Jimena);

        Assert.Equal("Cuatro en Línea", sesion.Juego);
        Assert.NotNull(sesion.IdPartidaActual);
    }
}
