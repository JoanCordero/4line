using System.Text.Json;
using FourLine.Domain.Games.ConnectFour;

namespace FourLine.Infrastructure.Partidas;

/// <summary>
/// Conversion entre la columna jsonb "tablero" y la matriz del motor.
/// </summary>
public static class TableroJson
{
    public static string Vacio()
    {
        return Serializar(new ConnectFourBoard().GetState());
    }

    public static string Serializar(int[][] tablero)
    {
        return JsonSerializer.Serialize(tablero);
    }

    public static int[][] Leer(string json)
    {
        return JsonSerializer.Deserialize<int[][]>(json)
            ?? throw new InvalidOperationException("Tablero vacio en la base de datos");
    }
}
