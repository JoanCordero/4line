namespace FourLine.Contracts;

/// <summary>Juegos que se pueden elegir. El valor coincide con juego.tipo.</summary>
public static class TiposJuego
{
    public const string CuatroEnLinea = "CUATRO_EN_LINEA";
    public const string Memoria = "MEMORIA";

    public static readonly IReadOnlyList<string> Disponibles = [CuatroEnLinea, Memoria];

    public static string Nombre(string tipo) => tipo switch
    {
        CuatroEnLinea => "Cuatro en Línea",
        Memoria => "Memoria",
        _ => tipo
    };
}
