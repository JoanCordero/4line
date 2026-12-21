using FourLine.Infrastructure.Persistence;
using FourLine.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FourLine.Infrastructure.Tests;

/// <summary>
/// Base de datos en memoria con los datos minimos de HT-01:
/// el juego Cuatro en Linea y tres jugadores de prueba.
/// </summary>
public static class BaseDatosPrueba
{
    public static readonly Guid Joan = Guid.Parse("00000000-0000-4000-8000-000000000001");
    public static readonly Guid Jimena = Guid.Parse("00000000-0000-4000-8000-000000000002");
    public static readonly Guid Tercero = Guid.Parse("00000000-0000-4000-8000-0000000000aa");

    public static DbContextOptions<FourLineDbContext> CrearOpciones()
    {
        var opciones = new DbContextOptionsBuilder<FourLineDbContext>()
            .UseInMemoryDatabase($"fourline-{Guid.NewGuid()}")
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        using var db = new FourLineDbContext(opciones);

        db.Juegos.Add(new Juego { IdJuego = 1, Tipo = "CUATRO_EN_LINEA", CantidadJugadores = 2 });
        db.Juegos.Add(new Juego { IdJuego = 2, Tipo = "MEMORIA", CantidadJugadores = 2 });

        db.Jugadors.Add(new Jugador { IdJugador = Joan, NombreUsuario = "Joan-Test", FechaRegistro = DateTime.UtcNow });
        db.Jugadors.Add(new Jugador { IdJugador = Jimena, NombreUsuario = "Jimena-Test", FechaRegistro = DateTime.UtcNow });
        db.Jugadors.Add(new Jugador { IdJugador = Tercero, NombreUsuario = "Tercero-Test", FechaRegistro = DateTime.UtcNow });

        db.SaveChanges();

        return opciones;
    }
}
