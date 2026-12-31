using System.Security.Cryptography;
using System.Text.Json;
using FourLine.Contracts;
using FourLine.Infrastructure.Partidas.Motores;
using FourLine.Infrastructure.Persistence;
using FourLine.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FourLine.Infrastructure.Sesiones;

/// <summary>
/// HU-05 (creacion de sesion basica), HU-06 (ingreso por codigo y confirmacion),
/// HU-07 (inicio con el juego elegido) y HU-10 (plan de partidas). El plan son
/// las partidas PENDIENTE de la sesion, en el orden de numero_partida.
/// </summary>
public sealed class SesionService
{
    public const string JuegoCuatroEnLinea = TiposJuego.CuatroEnLinea;

    // Sin O, 0, I ni 1 para evitar confusiones al dictar el codigo.
    // Sigue cumpliendo el CHECK ^[A-Z0-9]{6}$ de la tabla sesion.
    private const string AlfabetoCodigo = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int LongitudCodigo = 6;
    private const int IntentosCodigo = 10;

    /// <summary>Limite propuesto para que una sesion no crezca sin control.</summary>
    public const int MaximoPartidas = 20;

    private readonly FourLineDbContext db;
    private readonly Func<string> generarCodigo;
    private readonly RegistroMotores motores;

    public SesionService(FourLineDbContext db)
        : this(db, RegistroMotores.PorDefecto)
    {
    }

    public SesionService(FourLineDbContext db, RegistroMotores motores)
        : this(db, GenerarCodigo, motores)
    {
    }

    internal SesionService(FourLineDbContext db, Func<string> generarCodigo, RegistroMotores? motores = null)
    {
        this.db = db;
        this.generarCodigo = generarCodigo;
        this.motores = motores ?? RegistroMotores.PorDefecto;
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
    /// HU-07: el creador elige el juego; si no indica uno, Cuatro en Linea.
    /// </summary>
    public async Task<SesionDto> CrearAsync(
        Guid idJugador,
        string juego = JuegoCuatroEnLinea,
        CancellationToken ct = default)
    {
        await ObtenerJugadorAsync(idJugador, ct);

        if (!motores.Contiene(juego))
        {
            throw new ReglaNegocioException(
                TipoError.Invalido,
                "juego_no_disponible",
                "Ese juego no está disponible.");
        }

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
            await AgregarPlanAsync(sesion.IdSesion, PlanDe(juego), ct);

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
                .ThenInclude(p => p.IdJuegoNavigation)
            .SingleOrDefaultAsync(s => s.CodSesion == normalizado, ct)
            ?? throw SesionNoEncontrada();

        return ADto(sesion);
    }

    public async Task<SesionDto> ObtenerParaJugadorAsync(
        string codigo,
        Guid idJugador,
        CancellationToken ct = default)
    {
        await ObtenerJugadorAsync(idJugador, ct);

        var sesion = await ObtenerAsync(codigo, ct);

        bool esParticipante = sesion.Participantes.Any(
            p => p.IdJugador == idJugador);

        if (!esParticipante
            && sesion.Estado != EstadosSesion.EnEspera)
        {
            throw new ReglaNegocioException(
                TipoError.Prohibido,
                "no_participante",
                "No tienes acceso a esta sesion.");
        }

        return sesion;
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
    /// primera partida del plan con un estado inicial valido (CA-07.1).
    /// idPlan es el plan que el jugador estaba viendo: si el creador lo cambio
    /// mientras tanto, la confirmacion no vale para el plan nuevo (CA-10.1).
    /// </summary>
    public async Task<SesionDto> ConfirmarAsync(
        string codigo,
        Guid idJugador,
        Guid? idPlan = null,
        CancellationToken ct = default)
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

        if (idPlan is not null && idPlan != ADto(sesion).IdPlan)
        {
            throw new ReglaNegocioException(
                TipoError.Conflicto,
                "plan_cambiado",
                "El plan cambió. Revisalo y confirmá de nuevo.");
        }

        participante.Confirmado = true;

        if (sesion.Participantes.All(p => p.Confirmado))
            await IniciarPrimeraPartidaAsync(sesion, ct);

        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);

        return await ObtenerAsync(sesion.CodSesion, ct);
    }

    /// <summary>
    /// CA-10.1: el creador reemplaza el plan antes de iniciar; las
    /// confirmaciones previas dejan de valer. CA-10.2: un plan invalido se
    /// rechaza completo y el ultimo plan valido queda igual.
    /// </summary>
    public async Task<SesionDto> CambiarPlanAsync(
        string codigo,
        Guid idJugador,
        PlanRequest plan,
        CancellationToken ct = default)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);

        var sesion = await CargarParaActualizarAsync(codigo, ct);

        if (!sesion.Participantes.Any(p => p.IdJugador == idJugador && p.Posicion == 1))
        {
            throw new ReglaNegocioException(
                TipoError.Prohibido,
                "solo_creador",
                "Solo quien creó la sala puede cambiar el plan.");
        }

        if (sesion.Estado != EstadosSesion.EnEspera && sesion.Estado != EstadosSesion.Lista)
        {
            throw new ReglaNegocioException(
                TipoError.Conflicto,
                "sesion_iniciada",
                "El plan solo se puede cambiar antes de iniciar.");
        }

        ValidarPlan(plan);

        db.Partida.RemoveRange(sesion.Partida);
        await AgregarPlanAsync(sesion.IdSesion, plan, ct);

        foreach (var participante in sesion.Participantes)
            participante.Confirmado = false;

        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);

        return await ObtenerAsync(sesion.CodSesion, ct);
    }

    public Task<SesionDto> ContinuarPartidaAsync(
        string codigo,
        Guid idJugador,
        Guid idPartidaTerminada,
        CancellationToken ct = default)
    {
        return DecidirFinPartidaAsync(
            codigo,
            idJugador,
            idPartidaTerminada,
            DecisionesFinPartida.Siguiente,
            ct);
    }

    public async Task<SesionDto> DecidirFinPartidaAsync(
        string codigo,
        Guid idJugador,
        Guid idPartidaTerminada,
        string decision,
        CancellationToken ct = default)
{
    if (decision is not (
        DecisionesFinPartida.Revancha
        or DecisionesFinPartida.Menu
        or DecisionesFinPartida.Siguiente))
    {
        throw new ReglaNegocioException(
            TipoError.Invalido,
            "decision_invalida",
            "La decision seleccionada no es valida.");
    }

    await using var transaccion =
        await db.Database.BeginTransactionAsync(ct);

    var sesion = await CargarParaActualizarAsync(codigo, ct);

    var participante = sesion.Participantes
        .SingleOrDefault(p => p.IdJugador == idJugador)
        ?? throw new ReglaNegocioException(
            TipoError.Prohibido,
            "no_participante",
            "El jugador no pertenece a esta sesion.");

    if (sesion.Estado is not (
        EstadosSesion.EnCurso or EstadosSesion.Finalizada))
    {
        throw new ReglaNegocioException(
            TipoError.Conflicto,
            "sesion_no_disponible",
            "La sesion no admite esta operacion.");
    }

    var terminada = sesion.Partida.SingleOrDefault(
        p => p.IdPartida == idPartidaTerminada
             && p.Estado == EstadosPartida.Finalizada);

    if (terminada is null)
    {
        throw new ReglaNegocioException(
            TipoError.Conflicto,
            "partida_no_finalizada",
            "La partida debe estar finalizada.");
    }

    var actual = sesion.Partida
        .Where(p => p.Estado is
            EstadosPartida.EnCurso or EstadosPartida.Finalizada)
        .OrderByDescending(p => p.NumeroPartida)
        .FirstOrDefault();

    // Una solicitud repetida no debe iniciar otra partida.
    if (actual?.IdPartida != terminada.IdPartida)
        return ADto(sesion);

    string? decisionRival = participante.Posicion == 1
        ? terminada.DecisionPosicion2
        : terminada.DecisionPosicion1;

    string? decisionPropia = participante.Posicion == 1
        ? terminada.DecisionPosicion1
        : terminada.DecisionPosicion2;

    if (decision == DecisionesFinPartida.Revancha)
    {
        if (decisionRival == DecisionesFinPartida.Menu
            || decisionRival == DecisionesFinPartida.Siguiente
            || decisionPropia == DecisionesFinPartida.Menu)
        {
            throw new ReglaNegocioException(
                TipoError.Conflicto,
                "revancha_rechazada",
                "Elige continuar o volver al menu.");
        }

        if (sesion.Partida.Count >= MaximoPartidas)
            throw DemasiadasPartidas();
    }

    if (participante.Posicion == 1)
        terminada.DecisionPosicion1 = decision;
    else
        terminada.DecisionPosicion2 = decision;

    // Opción 1: siguiente partida.
    if (decision == DecisionesFinPartida.Siguiente)
    {
        var siguiente = sesion.Partida
            .Where(p => p.Estado == EstadosPartida.Pendiente
                        && p.NumeroPartida > terminada.NumeroPartida)
            .OrderBy(p => p.NumeroPartida)
            .FirstOrDefault();

        if (siguiente is null)
        {
            throw new ReglaNegocioException(
                TipoError.Conflicto,
                "sin_partidas_pendientes",
                "No quedan partidas pendientes.");
        }

        IniciarPartida(sesion, siguiente);
        sesion.Estado = EstadosSesion.EnCurso;
    }

    // Opción 2: ambos aceptaron jugar de nuevo.
    else if (
        terminada.DecisionPosicion1 == DecisionesFinPartida.Revancha
        && terminada.DecisionPosicion2 == DecisionesFinPartida.Revancha)
    {
        await CrearRevanchaAsync(sesion, terminada, ct);
    }

    // Opción 3: volver al menú.
    // Solo se registra la decisión. No se borra la sesión.

    await db.SaveChangesAsync(ct);
    await transaccion.CommitAsync(ct);

    return await ObtenerAsync(sesion.CodSesion, ct);
}

    private async Task CrearRevanchaAsync(
        Sesion sesion,
        Partidum terminada,
        CancellationToken ct)
{
    var pendientes = sesion.Partida
        .Where(p => p.Estado == EstadosPartida.Pendiente
                    && p.NumeroPartida > terminada.NumeroPartida)
        .OrderByDescending(p => p.NumeroPartida)
        .ToList();

    // Desplazar las partidas pendientes en orden descendente.
    foreach (var pendiente in pendientes)
    {
        pendiente.NumeroPartida++;

        await db.SaveChangesAsync(ct);
    }

    var revancha = new Partidum
    {
        IdPartida = Guid.NewGuid(),
        IdSesion = sesion.IdSesion,
        IdSesionNavigation = sesion,
        IdJuego = terminada.IdJuego,
        IdJuegoNavigation = terminada.IdJuegoNavigation,
        IdPartidaOrigen = terminada.IdPartida,
        NumeroPartida = terminada.NumeroPartida + 1,
        Estado = EstadosPartida.Pendiente,
        Configuracion = terminada.Configuracion
    };

    db.Partida.Add(revancha);

    IniciarPartida(sesion, revancha);

    sesion.Estado = EstadosSesion.EnCurso;
}

    private void ValidarPlan(PlanRequest plan)
    {
        if (plan.Bloques is not { Count: > 0 })
            throw PlanInvalido("El plan necesita al menos una partida.");

        foreach (var bloque in plan.Bloques)
        {
            if (bloque?.Juego is null || !motores.Contiene(bloque.Juego))
                throw PlanInvalido("El plan incluye un juego que no está disponible.");

            if (bloque.Cantidad < 1 || bloque.Cantidad != decimal.Truncate(bloque.Cantidad))
                throw PlanInvalido("La cantidad de partidas debe ser un número entero mayor o igual a 1.");

            // Por bloque, antes de sumar: evita desbordar con numeros enormes.
            if (bloque.Cantidad > MaximoPartidas)
                throw DemasiadasPartidas();

            var habilitados = motores.Obtener(bloque.Juego).Parametros;

            foreach (var (nombre, valor) in bloque.Parametros ?? new Dictionary<string, int>())
            {
                if (!habilitados.TryGetValue(nombre, out int permitido))
                    throw PlanInvalido($"{TiposJuego.Nombre(bloque.Juego)} no admite el parámetro \"{nombre}\".");

                if (valor != permitido)
                    throw PlanInvalido($"{TiposJuego.Nombre(bloque.Juego)} solo admite {nombre} = {permitido}.");
            }
        }

        if (plan.Bloques.Sum(b => b.Cantidad) > MaximoPartidas)
            throw DemasiadasPartidas();
    }

    private static ReglaNegocioException DemasiadasPartidas()
    {
        return PlanInvalido($"Una sesión admite como máximo {MaximoPartidas} partidas.");
    }

    private static ReglaNegocioException PlanInvalido(string mensaje)
    {
        return new ReglaNegocioException(TipoError.Invalido, "plan_invalido", mensaje);
    }

    private static PlanRequest PlanDe(string juego) => new([new BloquePlanDto(juego, 1)]);

    private async Task AgregarPlanAsync(Guid idSesion, PlanRequest plan, CancellationToken ct)
    {
        var juegos = await db.Juegos.ToDictionaryAsync(j => j.Tipo, ct);
        int numero = 1;

        foreach (var bloque in plan.Bloques)
        {
            if (!juegos.TryGetValue(bloque.Juego, out var juego))
                throw new InvalidOperationException($"Falta el juego {bloque.Juego} en la tabla juego");

            for (int i = 0; i < (int)bloque.Cantidad; i++)
            {
                db.Partida.Add(new Partidum
                {
                    IdPartida = Guid.NewGuid(),
                    IdJuego = juego.IdJuego,
                    IdSesion = idSesion,
                    NumeroPartida = numero++,
                    Estado = EstadosPartida.Pendiente,
                    Configuracion = JsonSerializer.Serialize(motores.Obtener(bloque.Juego).Parametros)
                });
            }
        }
    }

    private async Task IniciarPrimeraPartidaAsync(Sesion sesion, CancellationToken ct)
    {
        // Salas creadas antes de HU-07: no tienen una partida guardada.
        if (sesion.Partida.Count == 0)
            await AgregarPlanAsync(sesion.IdSesion, PlanDe(JuegoCuatroEnLinea), ct);

        IniciarPartida(sesion, sesion.Partida.OrderBy(p => p.NumeroPartida).First());
        sesion.Estado = EstadosSesion.EnCurso;
    }

    private void IniciarPartida(Sesion sesion, Partidum partida)
    {
        var inicio = DateTime.UtcNow;

        partida.Estado = EstadosPartida.EnCurso;
        partida.FechaInicio = inicio;

        // Empieza el creador (plaza 1). La alternancia del primer turno entre
        // HU-11: alternar el turno inicial entre partidas.
        int posicionInicial = partida.NumeroPartida % 2 == 1
            ? 1
            : 2;

        var primero = sesion.Participantes.Single(
            p => p.Posicion == posicionInicial);

        db.EstadoPartida.Add(new EstadoPartidum
        {
            IdPartida = partida.IdPartida,
            IdSesion = sesion.IdSesion,
            IdParticipanteTurno = primero.IdParticipante,
            Tablero = motores.Obtener(partida.IdJuegoNavigation.Tipo).CrearTablero(),
            Version = 0,
            FechaActualizacion = inicio
        });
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
                .ThenInclude(p => p.IdJuegoNavigation)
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

        var plan = sesion.Partida
            .OrderBy(p => p.NumeroPartida)
            .Select(p => new PartidaPlanDto(p.IdPartida, p.NumeroPartida, p.IdJuegoNavigation.Tipo, p.Estado, p.DecisionPosicion1, p.DecisionPosicion2, p.IdPartidaOrigen))
            .ToList();

        var tipos = plan.Select(p => p.Juego)
            .DefaultIfEmpty(JuegoCuatroEnLinea)
            .Distinct();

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
            string.Join(" y ", tipos.Select(TiposJuego.Nombre)),
            Math.Max(1, plan.Count),
            plan);
    }

    internal static ParticipanteDto ADto(Participante p)
    {
        return new ParticipanteDto(
            p.IdParticipante,
            p.IdJugador,
            p.IdJugadorNavigation?.NombreUsuario ?? string.Empty,
            p.Posicion,
            p.Confirmado,
            p.SuspensionConfirmada,
            p.ReanudacionConfirmada);
    }

    public async Task<IReadOnlyList<SesionDto>>
        ListarNoFinalizadasAsync(
            Guid idJugador,
            CancellationToken ct = default)
    {
        await ObtenerJugadorAsync(idJugador, ct);

        var sesiones = await db.Sesions
            .AsNoTracking()
            .Include(s => s.Participantes)
                .ThenInclude(p => p.IdJugadorNavigation)
            .Include(s => s.Partida)
                .ThenInclude(p => p.IdJuegoNavigation)
            .Where(s => s.Participantes.Any(
                p => p.IdJugador == idJugador))
            .Where(s =>
                s.Estado != EstadosSesion.Finalizada
                && s.Estado != EstadosSesion.Cancelada)
            .OrderByDescending(s => s.FechaCreacion)
            .ToListAsync(ct);

        return sesiones.Select(s => ADto(s)).ToList();
    }

    public async Task<SesionDto> SolicitarSuspensionAsync(
        string codigo,
        Guid idJugador,
        bool aceptar,
        CancellationToken ct = default)
    {
        await using var transaccion =
            await db.Database.BeginTransactionAsync(ct);

        var sesion = await CargarParaActualizarAsync(codigo, ct);

        var participante = sesion.Participantes
            .SingleOrDefault(p => p.IdJugador == idJugador)
            ?? throw new ReglaNegocioException(
                TipoError.Prohibido,
                "no_participante",
                "El jugador no pertenece a esta sesion.");

        if (sesion.Estado == EstadosSesion.Suspendida && aceptar)
            return ADto(sesion);

        if (sesion.Estado != EstadosSesion.EnCurso)
        {
            throw new ReglaNegocioException(
                TipoError.Conflicto,
                "sesion_no_disponible",
                "Solo se pueden suspender sesiones en curso.");
        }

        if (aceptar)
        {
            participante.SuspensionConfirmada = true;

            if (sesion.Participantes.Count == 2
                && sesion.Participantes.All(
                    p => p.SuspensionConfirmada))
            {
                sesion.Estado = EstadosSesion.Suspendida;
            }
        }
        else
        {
            foreach (var jugador in sesion.Participantes)
            {
                jugador.SuspensionConfirmada = false;
            }
        }

        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);

        return await ObtenerAsync(sesion.CodSesion, ct);
    }

    public async Task<SesionDto> ReanudarAsync(
        string codigo,
        Guid idJugador,
        bool aceptar,
        CancellationToken ct = default)
    {
        await using var transaccion =
            await db.Database.BeginTransactionAsync(ct);

        var sesion = await CargarParaActualizarAsync(codigo, ct);

        var participante = sesion.Participantes
            .SingleOrDefault(p => p.IdJugador == idJugador)
            ?? throw new ReglaNegocioException(
                TipoError.Prohibido,
                "no_participante",
                "El jugador no pertenece a esta sesion.");

        if (sesion.Estado == EstadosSesion.EnCurso && aceptar)
            return ADto(sesion);

        if (sesion.Estado != EstadosSesion.Suspendida)
        {
            throw new ReglaNegocioException(
                TipoError.Conflicto,
                "sesion_no_suspendida",
                "La sesion no esta suspendida.");
        }

        if (aceptar)
        {
            participante.ReanudacionConfirmada = true;

            if (sesion.Participantes.Count == 2
                && sesion.Participantes.All(
                    p => p.ReanudacionConfirmada))
            {
                sesion.Estado = EstadosSesion.EnCurso;

                foreach (var jugador in sesion.Participantes)
                {
                    jugador.SuspensionConfirmada = false;
                    jugador.ReanudacionConfirmada = false;
                }
            }
        }
        else
        {
            foreach (var jugador in sesion.Participantes)
            {
                jugador.ReanudacionConfirmada = false;
            }
        }

        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);

        return await ObtenerAsync(sesion.CodSesion, ct);
    }
}
