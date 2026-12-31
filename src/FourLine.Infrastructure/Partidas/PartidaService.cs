using System.Text.Json;
using FourLine.Contracts;
using FourLine.Infrastructure.Partidas.Motores;
using FourLine.Infrastructure.Persistence;
using FourLine.Infrastructure.Persistence.Entities;
using FourLine.Infrastructure.Sesiones;
using Microsoft.EntityFrameworkCore;

namespace FourLine.Infrastructure.Partidas;

/// <summary>
/// HU-04: validacion de jugadas en el servidor y estado confirmado.
/// El cliente envia la columna o la carta; el servidor decide si la jugada es
/// valida, la guarda una sola vez y devuelve el estado vigente. Las reglas de
/// cada juego estan en su motor (IMotorJuego).
/// </summary>
public sealed class PartidaService
{
    private readonly FourLineDbContext db;
    private readonly RegistroMotores motores;
    private readonly TimeProvider reloj;

    public PartidaService(FourLineDbContext db)
        : this(db, RegistroMotores.PorDefecto, TimeProvider.System)
    {
    }

    public PartidaService(FourLineDbContext db, RegistroMotores motores, TimeProvider reloj)
    {
        this.db = db;
        this.motores = motores;
        this.reloj = reloj;
    }

    private DateTime Ahora => reloj.GetUtcNow().UtcDateTime;


    private async Task BloquearSesionYPartidaAsync(
        Guid idPartida,
        CancellationToken ct)
    {
        var idSesion = await db.Partida
            .AsNoTracking()
            .Where(p => p.IdPartida == idPartida)
            .Select(p => (Guid?)p.IdSesion)
            .SingleOrDefaultAsync(ct)
            ?? throw new ReglaNegocioException(
                TipoError.NoEncontrado,
                "partida_no_encontrada",
                "No existe la partida.");

        await db.BloquearSesionAsync(idSesion, ct);
        await db.BloquearEstadoPartidaAsync(idPartida, ct);
    }
    /// <summary>
    /// Estado vigente de la partida. Solo lo pueden consultar sus participantes.
    /// </summary>
    public async Task<EstadoPartidaDto> ObtenerEstadoAsync(Guid idPartida, Guid idJugador, CancellationToken ct = default)
    {
        var (partida, estado) = await CargarAsync(idPartida, seguimiento: false, ct);

        ValidarParticipante(partida, idJugador);

        return await ADtoAsync(partida, estado, ct);
    }

    public async Task<bool> EsParticipanteAsync(Guid idPartida, Guid idJugador, CancellationToken ct = default)
    {
        return await db.Partida
            .AnyAsync(p => p.IdPartida == idPartida
                && p.IdSesionNavigation.Participantes.Any(x => x.IdJugador == idJugador), ct);
    }

    /// <summary>
    /// CA-04.1: una jugada valida del jugador de turno se aplica una sola vez.
    /// CA-04.2: una jugada fuera de turno, repetida (mismo IdAccion) o enviada
    /// desde una version vieja no modifica el estado; se devuelve el vigente.
    /// </summary>
    public async Task<JugadaResponse> JugarAsync(
        Guid idPartida,
        Guid idJugador,
        JugadaRequest solicitud,
        CancellationToken ct = default)
    {
        try
        {
            return await JugarEnTransaccionAsync(idPartida, idJugador, solicitud, ct);
        }
        catch (DbUpdateException)
        {
            // Carrera perdida: otra solicitud guardo primero (misma version o
            // mismo IdAccion). Se descarta lo propio y se responde con el
            // estado confirmado, sin aplicar una segunda modificacion.
            db.ChangeTracker.Clear();

            var (partida, estado) = await CargarAsync(idPartida, seguimiento: false, ct);
            bool repetida = await db.Jugada.AnyAsync(j => j.IdAccion == solicitud.IdAccion, ct);

            return new JugadaResponse(
                repetida ? ResultadoJugada.Repetida : ResultadoJugada.EstadoDesactualizado,
                repetida
                    ? "La jugada ya habia sido registrada."
                    : "El estado cambio mientras se procesaba la jugada.",
                await ADtoAsync(partida, estado, ct));
        }
    }

    private async Task<JugadaResponse> JugarEnTransaccionAsync(
        Guid idPartida,
        Guid idJugador,
        JugadaRequest solicitud,
        CancellationToken ct)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);

        await BloquearSesionYPartidaAsync(idPartida, ct);

        var (partida, estado) = await CargarAsync(idPartida, seguimiento: true, ct);

        var participante = partida.IdSesionNavigation.Participantes
            .SingleOrDefault(p => p.IdJugador == idJugador);

        if (participante is null)
        {
            return new JugadaResponse(
                ResultadoJugada.NoParticipante,
                "El jugador no pertenece a esta partida.",
                null);
        }

        // 1. Reintento de una accion ya registrada: no se aplica otra vez.
        var previa = await db.Jugada
            .AsNoTracking()
            .SingleOrDefaultAsync(j => j.IdAccion == solicitud.IdAccion, ct);

        if (previa is not null)
        {
            if (previa.IdPartida != idPartida || previa.IdParticipante != participante.IdParticipante)
            {
                return new JugadaResponse(
                    ResultadoJugada.Invalida,
                    "El identificador de accion ya fue usado en otra jugada.",
                    await ADtoAsync(partida, estado, ct));
            }

            return new JugadaResponse(
                ResultadoJugada.Repetida,
                "La jugada ya habia sido registrada.",
                await ADtoAsync(partida, estado, ct));
        }

        // 2. Partida terminada (CA-02.3).
        if (partida.Estado != EstadosPartida.EnCurso)
        {
            return new JugadaResponse(
                ResultadoJugada.PartidaFinalizada,
                "La partida ya termino.",
                await ADtoAsync(partida, estado, ct));
        }

        if (partida.IdSesionNavigation.Estado != EstadosSesion.EnCurso)
        {
            return new JugadaResponse(
                ResultadoJugada.SesionNoDisponible,
                "La sesion no esta en curso.",
                await ADtoAsync(partida, estado, ct));
        }

        // 3. El cliente jugaba sobre un estado viejo.
        if (solicitud.Version != estado.Version)
        {
            return new JugadaResponse(
                ResultadoJugada.EstadoDesactualizado,
                "El tablero cambio. Se cargo el estado vigente.",
                await ADtoAsync(partida, estado, ct));
        }

        // 4. Turno.
        if (estado.IdParticipanteTurno != participante.IdParticipante)
        {
            return new JugadaResponse(
                ResultadoJugada.FueraDeTurno,
                "No es tu turno.",
                await ADtoAsync(partida, estado, ct));
        }

        // 5. Reglas del motor del juego.
        var ahora = Ahora;
        var jugada = motores.Obtener(partida.IdJuegoNavigation.Tipo)
            .Jugar(estado.Tablero, participante.Posicion, solicitud, ahora);

        if (jugada.Error is not null)
        {
            return new JugadaResponse(
                ResultadoJugada.Invalida,
                jugada.Error,
                await ADtoAsync(partida, estado, ct));
        }

        int numeroJugada = await db.Jugada.CountAsync(j => j.IdPartida == idPartida, ct) + 1;

        db.Jugada.Add(new Jugadum
        {
            IdJugada = Guid.NewGuid(),
            IdAccion = solicitud.IdAccion,
            IdPartida = idPartida,
            IdSesion = partida.IdSesion,
            IdParticipante = participante.IdParticipante,
            NumeroJugada = numeroJugada,
            Accion = jugada.Accion,
            FechaJugada = ahora
        });

        var rival = partida.IdSesionNavigation.Participantes
            .Single(p => p.IdParticipante != participante.IdParticipante);

        Aplicar(partida, estado, jugada, ahora);

        if (jugada.Finalizada)
        {
            await RegistrarFinAsync(
                partida,
                jugada.Ganador,
                participante,
                rival,
                ahora,
                ct);
        }
        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);

        return new JugadaResponse(
            ResultadoJugada.Aplicada,
            "Jugada aplicada.",
            await ADtoAsync(partida, estado, ct));
    }

    /// <summary>
    /// CA-08.2: pasado el tiempo de muestra, oculta las dos cartas diferentes y
    /// cede el turno. Cualquiera de los dos clientes lo solicita; el servidor
    /// decide si ya corresponde, y repetirlo no provoca otro cambio.
    /// </summary>
    public async Task<(EstadoPartidaDto Estado, bool Cambio)> ResolverAsync(
        Guid idPartida,
        Guid idJugador,
        CancellationToken ct = default)
    {
        try
        {
            await using var transaccion = await db.Database.BeginTransactionAsync(ct);

            await BloquearSesionYPartidaAsync(idPartida, ct);

            var (partida, estado) = await CargarAsync(idPartida, seguimiento: true, ct);
            ValidarParticipante(partida, idJugador);

            var turno = partida.IdSesionNavigation.Participantes
                .SingleOrDefault(p => p.IdParticipante == estado.IdParticipanteTurno);

            if (partida.Estado != EstadosPartida.EnCurso || turno is null
            || partida.IdSesionNavigation.Estado != EstadosSesion.EnCurso
            || turno is null)
                return (await ADtoAsync(partida, estado, ct), false);

            var ahora = Ahora;
            var cambio = motores.Obtener(partida.IdJuegoNavigation.Tipo)
                .ResolverPendiente(estado.Tablero, turno.Posicion, ahora);

            if (cambio is null)
                return (await ADtoAsync(partida, estado, ct), false);

            Aplicar(partida, estado, cambio, ahora);

            await db.SaveChangesAsync(ct);
            await transaccion.CommitAsync(ct);

            return (await ADtoAsync(partida, estado, ct), true);
        }
        catch (DbUpdateException)
        {
            // El otro cliente lo resolvio primero.
            db.ChangeTracker.Clear();
            return (await ObtenerEstadoAsync(idPartida, idJugador, ct), false);
        }
    }

    private static void Aplicar(Partidum partida, EstadoPartidum estado, JugadaMotor jugada, DateTime ahora)
    {
        estado.Tablero = jugada.Tablero;
        estado.Version += 1;
        estado.FechaActualizacion = ahora;
        estado.IdParticipanteTurno = jugada.Turno is int posicion
            ? partida.IdSesionNavigation.Participantes.Single(p => p.Posicion == posicion).IdParticipante
            : null;
    }

    private static void ValidarParticipante(Partidum partida, Guid idJugador)
    {
        if (!partida.IdSesionNavigation.Participantes.Any(p => p.IdJugador == idJugador))
        {
            throw new ReglaNegocioException(
                TipoError.Prohibido,
                "no_participante",
                "El jugador no pertenece a esta partida.");
        }
    }

    private async Task RegistrarFinAsync(
        Partidum partida,
        int? ganador,
        Participante jugador,
        Participante rival,
        DateTime ahora,
        CancellationToken ct)
    {
        partida.Estado = EstadosPartida.Finalizada;
        partida.FechaFin = ahora;

         bool hayPartidasPendientes = await db.Partida.AnyAsync(
            p => p.IdSesion == partida.IdSesion
                && p.Estado == EstadosPartida.Pendiente,
            ct);

        if (!hayPartidasPendientes)
        {
            partida.IdSesionNavigation.Estado =
                EstadosSesion.Finalizada;
        }

        string resultadoJugador = Resultado(jugador.Posicion, ganador);
        string resultadoRival = Resultado(rival.Posicion, ganador);

        db.Resultados.Add(new Resultado
        {
            IdResultado = Guid.NewGuid(),
            IdPartida = partida.IdPartida,
            IdSesion = partida.IdSesion,
            IdParticipante = jugador.IdParticipante,
            Resultado1 = resultadoJugador
        });

        db.Resultados.Add(new Resultado
        {
            IdResultado = Guid.NewGuid(),
            IdPartida = partida.IdPartida,
            IdSesion = partida.IdSesion,
            IdParticipante = rival.IdParticipante,
            Resultado1 = resultadoRival
        });
    }

    private static string Resultado(int posicion, int? ganador)
    {
        if (ganador is null)
            return "EMPATE";

        return ganador == posicion ? "VICTORIA" : "DERROTA";
    }

    private async Task<(Partidum Partida, EstadoPartidum Estado)> CargarAsync(
        Guid idPartida,
        bool seguimiento,
        CancellationToken ct)
    {
        IQueryable<Partidum> consulta = db.Partida
            .Include(p => p.IdJuegoNavigation)
            .Include(p => p.IdSesionNavigation)
                .ThenInclude(s => s.Participantes)
                    .ThenInclude(x => x.IdJugadorNavigation);

        if (!seguimiento)
            consulta = consulta.AsNoTracking();

        var partida = await consulta.SingleOrDefaultAsync(p => p.IdPartida == idPartida, ct)
            ?? throw new ReglaNegocioException(
                TipoError.NoEncontrado,
                "partida_no_encontrada",
                "No existe la partida.");

        IQueryable<EstadoPartidum> estados = db.EstadoPartida;

        if (!seguimiento)
            estados = estados.AsNoTracking();

        var estado = await estados.SingleOrDefaultAsync(e => e.IdPartida == idPartida, ct)
            ?? throw new ReglaNegocioException(
                TipoError.NoEncontrado,
                "estado_no_encontrado",
                "La partida no tiene estado inicial.");

        return (partida, estado);
    }

    private async Task<EstadoPartidaDto> ADtoAsync(Partidum partida, EstadoPartidum estado, CancellationToken ct)
    {
        var ultimaJugada = await db.Jugada
            .AsNoTracking()
            .Where(j => j.IdPartida == partida.IdPartida)
            .OrderByDescending(j => j.NumeroJugada)
            .FirstOrDefaultAsync(ct);

        var participantes = partida.IdSesionNavigation.Participantes;

        int? turno = participantes
            .Where(p => p.IdParticipante == estado.IdParticipanteTurno)
            .Select(p => (int?)p.Posicion)
            .SingleOrDefault();

        UltimaJugadaDto? ultima = null;

        if (ultimaJugada is not null)
        {
            using var accion = JsonDocument.Parse(ultimaJugada.Accion);
            int posicion = participantes
                .Single(p => p.IdParticipante == ultimaJugada.IdParticipante)
                .Posicion;

            // Solo Cuatro en Linea publica la ultima jugada (columna y fila).
            if (accion.RootElement.TryGetProperty("columna", out var columna))
            {
                ultima = new UltimaJugadaDto(
                    ultimaJugada.NumeroJugada,
                    posicion,
                    columna.GetInt32(),
                    accion.RootElement.TryGetProperty("fila", out var f) ? f.GetInt32() : 0);
            }
        }

        string juego = partida.IdJuegoNavigation.Tipo;

        var plan = await db.Partida
            .AsNoTracking()
            .Where(p => p.IdSesion == partida.IdSesion)
            .OrderBy(p => p.NumeroPartida)
            .Select(p => new
            {
                p.IdPartida,
                p.Estado
            })
            .ToListAsync(ct);

        var partidaActual = plan.LastOrDefault(
            p => p.Estado == EstadosPartida.EnCurso
                || p.Estado == EstadosPartida.Finalizada);

        var resultadosSesion = await db.Resultados
            .AsNoTracking()
            .Where(r => r.IdSesion == partida.IdSesion)
            .Select(r => new
        {
            r.IdParticipante,
            r.Resultado1
        })
        .ToListAsync(ct);

        var marcador = participantes
        .OrderBy(p => p.Posicion)
        .Select(p => new MarcadorJugadorDto(
            p.Posicion,
            resultadosSesion.Count(r =>
                r.IdParticipante == p.IdParticipante
                && r.Resultado1 == "VICTORIA"),
            resultadosSesion.Count(r =>
                r.IdParticipante == p.IdParticipante
                && r.Resultado1 == "DERROTA"),
            resultadosSesion.Count(r =>
                r.IdParticipante == p.IdParticipante
                && r.Resultado1 == "EMPATE")))
        .ToList();

        var publico = new EstadoPartidaDto(
            partida.IdPartida,
            partida.IdSesion,
            partida.NumeroPartida,
            partida.Estado,
            estado.Version,
            [],
            turno,
            null,
            false,
            participantes.OrderBy(p => p.Posicion).Select(p => SesionService.ADto(p)).ToList(),
            ultima,
            juego,
            CodigoSesion: partida.IdSesionNavigation.CodSesion,
            CantidadPartidas: plan.Count,
            PartidasPendientes: plan.Count(
                p => p.Estado == EstadosPartida.Pendiente),
            IdPartidaActual: partidaActual?.IdPartida,
            Marcador: marcador,
            EstadoSesion: partida.IdSesionNavigation.Estado);

        return motores.Obtener(juego).Publicar(publico, estado.Tablero, Ahora);
    }
}
