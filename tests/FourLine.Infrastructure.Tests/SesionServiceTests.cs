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
}
