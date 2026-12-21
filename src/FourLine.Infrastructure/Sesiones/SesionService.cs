using System.Security.Cryptography;
using FourLine.Contracts;
using FourLine.Infrastructure.Partidas;
using FourLine.Infrastructure.Persistence;
using FourLine.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FourLine.Infrastructure.Sesiones;

/// <summary>
/// HU-05 (creacion de sesion basica) y HU-06 (ingreso por codigo y confirmacion).
/// </summary>
public sealed class SesionService
{
    public const string JuegoCuatroEnLinea = "CUATRO_EN_LINEA";

    // Sin O, 0, I ni 1 para evitar confusiones al dictar el codigo.
    // Sigue cumpliendo el CHECK ^[A-Z0-9]{6}$ de la tabla sesion.
    private const string AlfabetoCodigo = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int LongitudCodigo = 6;
    private const int IntentosCodigo = 10;

    private readonly FourLineDbContext db;
    private readonly Func<string> generarCodigo;

    public SesionService(FourLineDbContext db)
        : this(db, GenerarCodigo)
    {
    }

    internal SesionService(FourLineDbContext db, Func<string> generarCodigo)
    {
        this.db = db;
        this.generarCodigo = generarCodigo;
    }

    public static string GenerarCodigo()
    {
        return RandomNumberGenerator.GetString(AlfabetoCodigo, LongitudCodigo);
    }

    public static string NormalizarCodigo(string? codigo)
    {
        return (codigo ?? string.Empty).Trim().ToUpperInvariant();
    }

    public async Task<IReadOnlyList<JugadorDto>> ListarJugadoresAsync(CancellationToken ct = default)
    {
        return await db.Jugadors
            .AsNoTracking()
            .OrderBy(j => j.NombreUsuario)
            .Select(j => new JugadorDto(j.IdJugador, j.NombreUsuario))
            .ToListAsync(ct);
    }

    /// <summary>
    /// CA-05.1: guarda la sala con el creador en la plaza 1, una plaza libre
    /// y un codigo unico. CA-05.2: queda EN_ESPERA.
    /// </summary>
    public async Task<SesionDto> CrearAsync(Guid idJugador, CancellationToken ct = default)
    {
        await ObtenerJugadorAsync(idJugador, ct);

        for (int intento = 0; intento < IntentosCodigo; intento++)
        {
            string codigo = generarCodigo();

            if (await db.Sesions.AnyAsync(s => s.CodSesion == codigo, ct))
                continue;

            var sesion = new Sesion
            {
                IdSesion = Guid.NewGuid(),
                CodSesion = codigo,
                Estado = EstadosSesion.EnEspera,
                FechaCreacion = DateTime.UtcNow
            };

            sesion.Participantes.Add(new Participante
            {
                IdParticipante = Guid.NewGuid(),
                IdJugador = idJugador,
                IdSesion = sesion.IdSesion,
                Posicion = 1,
                Confirmado = false
            });

            db.Sesions.Add(sesion);

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)
            {
                // Otro creador obtuvo el mismo codigo entre la consulta y el guardado.
                db.ChangeTracker.Clear();
                continue;
            }

            return await ObtenerAsync(codigo, ct);
        }

        throw new InvalidOperationException("No se pudo generar un codigo de sesion unico");
    }

    public async Task<SesionDto> ObtenerAsync(string codigo, CancellationToken ct = default)
    {
        string normalizado = NormalizarCodigo(codigo);

        var sesion = await db.Sesions
            .AsNoTracking()
            .Include(s => s.Participantes)
                .ThenInclude(p => p.IdJugadorNavigation)
            .Include(s => s.Partida)
            .SingleOrDefaultAsync(s => s.CodSesion == normalizado, ct)
            ?? throw SesionNoEncontrada();

        return ADto(sesion);
    }

    /// <summary>
    /// CA-06.1: con un codigo valido y una sesion disponible, el segundo
    /// jugador ocupa la plaza 2. CA-06.2: no se incorpora un tercero.
    /// Repetir la solicitud con el mismo jugador no crea otra plaza.
    /// </summary>
    public async Task<SesionDto> UnirseAsync(string codigo, Guid idJugador, CancellationToken ct = default)
    {
        await ObtenerJugadorAsync(idJugador, ct);

        await using var transaccion = await db.Database.BeginTransactionAsync(ct);

        var sesion = await CargarParaActualizarAsync(codigo, ct);

        if (sesion.Participantes.Any(p => p.IdJugador == idJugador))
            return ADto(sesion);

        if (sesion.Estado != EstadosSesion.EnEspera)
        {
            throw new ReglaNegocioException(
                TipoError.Conflicto,
                "sesion_no_disponible",
                "La sesion ya no admite jugadores.");
        }

        if (sesion.Participantes.Count >= 2)
        {
            throw new ReglaNegocioException(
                TipoError.Conflicto,
                "sesion_llena",
                "La sesion ya tiene dos jugadores.");
        }

        // Se agrega por el DbSet: con la clave ya asignada, agregarlo solo a
        // la coleccion haria que EF lo trate como una fila existente.
        db.Participantes.Add(new Participante
        {
            IdParticipante = Guid.NewGuid(),
            IdJugador = idJugador,
            IdSesion = sesion.IdSesion,
            Posicion = 2,
            Confirmado = false
        });

        sesion.Estado = EstadosSesion.Lista;

        try
        {
            await db.SaveChangesAsync(ct);
            await transaccion.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)
        {
            // Restriccion UNIQUE (id_sesion, posicion): alguien mas tomo la plaza.
            throw new ReglaNegocioException(
                TipoError.Conflicto,
                "sesion_llena",
                "La sesion ya tiene dos jugadores.");
        }

        return await ObtenerAsync(sesion.CodSesion, ct);
    }

    /// <summary>
    /// CA-05.2 y CA-06.2: la sesion solo inicia cuando hay dos jugadores
    /// distintos y ambos confirman. Al confirmar el segundo, se crea la
    /// primera partida de Cuatro en Linea con un estado inicial valido.
    /// </summary>
    public async Task<SesionDto> ConfirmarAsync(string codigo, Guid idJugador, CancellationToken ct = default)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);

        var sesion = await CargarParaActualizarAsync(codigo, ct);

        var participante = sesion.Participantes.SingleOrDefault(p => p.IdJugador == idJugador)
            ?? throw new ReglaNegocioException(
                TipoError.Prohibido,
                "no_participante",
                "El jugador no pertenece a esta sesion.");

        if (sesion.Estado == EstadosSesion.EnCurso && participante.Confirmado)
            return ADto(sesion);

        if (sesion.Estado == EstadosSesion.EnEspera || sesion.Participantes.Count < 2)
        {
            throw new ReglaNegocioException(
                TipoError.Conflicto,
                "faltan_jugadores",
                "La sesion necesita dos jugadores antes de confirmar.");
        }

        if (sesion.Estado != EstadosSesion.Lista)
        {
            throw new ReglaNegocioException(
                TipoError.Conflicto,
                "sesion_no_disponible",
                "La sesion no esta esperando confirmaciones.");
        }

        participante.Confirmado = true;

        if (sesion.Participantes.All(p => p.Confirmado))
            await IniciarPrimeraPartidaAsync(sesion, ct);

        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);

        return await ObtenerAsync(sesion.CodSesion, ct);
    }

    private async Task IniciarPrimeraPartidaAsync(Sesion sesion, CancellationToken ct)
    {
        var juego = await db.Juegos.SingleOrDefaultAsync(j => j.Tipo == JuegoCuatroEnLinea, ct)
            ?? throw new InvalidOperationException("Falta el juego CUATRO_EN_LINEA en la tabla juego");

        var inicio = DateTime.UtcNow;

        var partida = new Partidum
        {
            IdPartida = Guid.NewGuid(),
            IdJuego = juego.IdJuego,
            IdSesion = sesion.IdSesion,
            NumeroPartida = 1,
            FechaInicio = inicio,
            Estado = EstadosPartida.EnCurso,
            Configuracion = """{"filas":6,"columnas":7}"""
        };

        // Sprint 1: empieza el creador (plaza 1). La alternancia del primer
        // turno entre partidas se agrega con HU-11.
        var primero = sesion.Participantes.Single(p => p.Posicion == 1);

        db.Partida.Add(partida);
        db.EstadoPartida.Add(new EstadoPartidum
        {
            IdPartida = partida.IdPartida,
            IdSesion = sesion.IdSesion,
            IdParticipanteTurno = primero.IdParticipante,
            Tablero = TableroJson.Vacio(),
            Version = 0,
            FechaActualizacion = inicio
        });

        sesion.Estado = EstadosSesion.EnCurso;
    }

    private async Task<Sesion> CargarParaActualizarAsync(string codigo, CancellationToken ct)
    {
        string normalizado = NormalizarCodigo(codigo);

        var idSesion = await db.Sesions
            .Where(s => s.CodSesion == normalizado)
            .Select(s => (Guid?)s.IdSesion)
            .SingleOrDefaultAsync(ct)
            ?? throw SesionNoEncontrada();

        await db.BloquearSesionAsync(idSesion, ct);

        return await db.Sesions
            .Include(s => s.Participantes)
                .ThenInclude(p => p.IdJugadorNavigation)
            .Include(s => s.Partida)
            .SingleAsync(s => s.IdSesion == idSesion, ct);
    }

    private async Task<Jugador> ObtenerJugadorAsync(Guid idJugador, CancellationToken ct)
    {
        return await db.Jugadors.SingleOrDefaultAsync(j => j.IdJugador == idJugador, ct)
            ?? throw new ReglaNegocioException(
                TipoError.Prohibido,
                "jugador_desconocido",
                "El jugador indicado no existe.");
    }

    private static ReglaNegocioException SesionNoEncontrada()
    {
        return new ReglaNegocioException(
            TipoError.NoEncontrado,
            "sesion_no_encontrada",
            "No existe una sesion con ese codigo.");
    }

    internal static SesionDto ADto(Sesion sesion)
    {
        var partidaActual = sesion.Partida
            .Where(p => p.Estado == EstadosPartida.EnCurso || p.Estado == EstadosPartida.Finalizada)
            .OrderByDescending(p => p.NumeroPartida)
            .FirstOrDefault();

        return new SesionDto(
            sesion.IdSesion,
            sesion.CodSesion,
            sesion.Estado,
            sesion.FechaCreacion,
            sesion.Participantes
                .OrderBy(p => p.Posicion)
                .Select(p => ADto(p))
                .ToList(),
            partidaActual?.IdPartida,
            "Cuatro en Línea",
            1);
    }

    internal static ParticipanteDto ADto(Participante p)
    {
        return new ParticipanteDto(
            p.IdParticipante,
            p.IdJugador,
            p.IdJugadorNavigation?.NombreUsuario ?? string.Empty,
            p.Posicion,
            p.Confirmado);
    }
}
