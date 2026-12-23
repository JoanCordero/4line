namespace FourLine.Contracts;

public static class EstadosCarta
{
    public const string Oculta = "OCULTA";
    public const string Visible = "VISIBLE";
    public const string Emparejada = "EMPAREJADA";
}

/// <summary>
/// Vista publica de una carta. Valor solo viene cuando la carta esta a la
/// vista o emparejada; de una carta oculta el cliente no recibe la identidad.
/// </summary>
public sealed record CartaDto(int Numero, string Estado, int? Valor, int? Jugador);

/// <summary>
/// Vista publica de Memoria (HU-08). MsParaOcultar viene solo mientras hay dos
/// cartas diferentes a la vista: es el tiempo que falta para poder ocultarlas.
/// </summary>
public sealed record EstadoMemoriaDto(
    int Filas,
    int Columnas,
    IReadOnlyList<CartaDto> Cartas,
    int ParesJugador1,
    int ParesJugador2,
    int? MsParaOcultar);
