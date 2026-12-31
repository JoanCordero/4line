namespace FourLine.Contracts;

/// <summary>
/// HU-10: una linea del plan, por ejemplo "2 partidas de Memoria". Cantidad es
/// decimal para poder rechazar 1.5 con un mensaje claro en lugar de redondear.
/// </summary>
public sealed record BloquePlanDto(
    string Juego,
    decimal Cantidad,
    IReadOnlyDictionary<string, int>? Parametros = null);

/// <summary>Plan completo, en el orden en que se va a jugar.</summary>
public sealed record PlanRequest(IReadOnlyList<BloquePlanDto> Bloques);

/// <summary>Partida del plan, ya numerada.</summary>
public sealed record PartidaPlanDto(
    Guid IdPartida,
    int Numero,
    string Juego,
    string Estado,
    string? DecisionPosicion1 = null,
    string? DecisionPosicion2 = null,
    Guid? IdPartidaOrigen = null);