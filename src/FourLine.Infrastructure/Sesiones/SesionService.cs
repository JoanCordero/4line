using System.Security.Cryptography;
using FourLine.Contracts;
using FourLine.Infrastructure.Persistence;
using FourLine.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FourLine.Infrastructure.Sesiones;

/// <summary>
/// HU-05: creacion de sesion basica.
/// </summary>
public sealed class SesionService
{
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
