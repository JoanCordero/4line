using System.Text.Json;
using FourLine.Contracts;
using FourLine.Domain.Games.ConnectFour;
using FourLine.Infrastructure.Persistence;
using FourLine.Infrastructure.Persistence.Entities;
using FourLine.Infrastructure.Sesiones;
using Microsoft.EntityFrameworkCore;

namespace FourLine.Infrastructure.Partidas;

/// <summary>
/// HU-04: validacion de jugadas en el servidor y estado confirmado.
/// El cliente envia la columna; el servidor decide si la jugada es valida,
/// la guarda una sola vez y devuelve el estado vigente.
/// </summary>
public sealed class PartidaService
{
    private readonly FourLineDbContext db;

    public PartidaService(FourLineDbContext db)
    {
        this.db = db;
    }

    /// <summary>
    /// Estado vigente de la partida. Solo lo pueden consultar sus participantes.
    /// </summary>
    public async Task<EstadoPartidaDto> ObtenerEstadoAsync(Guid idPartida, Guid idJugador, CancellationToken ct = default)
    {
        var (partida, estado) = await CargarAsync(idPartida, seguimiento: false, ct);

        if (!partida.IdSesionNavigation.Participantes.Any(p => p.IdJugador == idJugador))
        {
            throw new ReglaNegocioException(
                TipoError.Prohibido,
                "no_participante",
                "El jugador no pertenece a esta partida.");
        }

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

        await db.BloquearEstadoPartidaAsync(idPartida, ct);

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

        // 5. Reglas del motor (HU-01 y HU-02).
        var tablero = new ConnectFourBoard(TableroJson.Leer(estado.Tablero), participante.Posicion);

        if (!tablero.TryPlay(participante.Posicion, solicitud.Columna, out int fila))
        {
            return new JugadaResponse(
                ResultadoJugada.Invalida,
                "Columna llena o inexistente.",
                await ADtoAsync(partida, estado, ct));
        }

        var ahora = DateTime.UtcNow;
        int numeroJugada = await db.Jugada.CountAsync(j => j.IdPartida == idPartida, ct) + 1;

        db.Jugada.Add(new Jugadum
        {
            IdJugada = Guid.NewGuid(),
            IdAccion = solicitud.IdAccion,
            IdPartida = idPartida,
            IdSesion = partida.IdSesion,
            IdParticipante = participante.IdParticipante,
            NumeroJugada = numeroJugada,
            Accion = JsonSerializer.Serialize(new { columna = solicitud.Columna, fila }),
            FechaJugada = ahora
        });

        var rival = partida.IdSesionNavigation.Participantes
            .Single(p => p.IdParticipante != participante.IdParticipante);

        estado.Tablero = TableroJson.Serializar(tablero.GetState());
        estado.Version += 1;
        estado.FechaActualizacion = ahora;
        estado.IdParticipanteTurno = tablero.IsFinished ? null : rival.IdParticipante;

        if (tablero.IsFinished)
            RegistrarFin(partida, tablero, participante, rival, ahora);

        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);

        return new JugadaResponse(
            ResultadoJugada.Aplicada,
            "Jugada aplicada.",
            await ADtoAsync(partida, estado, ct));
    }

    private void RegistrarFin(
        Partidum partida,
        ConnectFourBoard tablero,
        Participante jugador,
        Participante rival,
        DateTime ahora)
    {
        partida.Estado = EstadosPartida.Finalizada;
        partida.FechaFin = ahora;

        // Sprint 1: una sola partida por sesion.
        partida.IdSesionNavigation.Estado = EstadosSesion.Finalizada;

        string resultadoJugador = tablero.Winner.HasValue ? "VICTORIA" : "EMPATE";
        string resultadoRival = tablero.Winner.HasValue ? "DERROTA" : "EMPATE";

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

    private async Task<(Partidum Partida, EstadoPartidum Estado)> CargarAsync(
        Guid idPartida,
        bool seguimiento,
        CancellationToken ct)
    {
        IQueryable<Partidum> consulta = db.Partida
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

        var tablero = TableroJson.Leer(estado.Tablero);
        var participantes = partida.IdSesionNavigation.Participantes;

        int? turno = participantes
            .Where(p => p.IdParticipante == estado.IdParticipanteTurno)
            .Select(p => (int?)p.Posicion)
            .SingleOrDefault();

        int? ganador = null;
        bool empate = false;

        if (partida.Estado == EstadosPartida.Finalizada)
        {
            var motor = new ConnectFourBoard(tablero, turno);
            ganador = motor.Winner;
            empate = motor.IsDraw;
        }

        UltimaJugadaDto? ultima = null;

        if (ultimaJugada is not null)
        {
            var accion = JsonDocument.Parse(ultimaJugada.Accion).RootElement;
            int posicion = participantes
                .Single(p => p.IdParticipante == ultimaJugada.IdParticipante)
                .Posicion;

            ultima = new UltimaJugadaDto(
                ultimaJugada.NumeroJugada,
                posicion,
                accion.GetProperty("columna").GetInt32(),
                accion.TryGetProperty("fila", out var f) ? f.GetInt32() : 0);
        }

        return new EstadoPartidaDto(
            partida.IdPartida,
            partida.IdSesion,
            partida.NumeroPartida,
            partida.Estado,
            estado.Version,
            tablero,
            turno,
            ganador,
            empate,
            participantes.OrderBy(p => p.Posicion).Select(p => SesionService.ADto(p)).ToList(),
            ultima);
    }
}
