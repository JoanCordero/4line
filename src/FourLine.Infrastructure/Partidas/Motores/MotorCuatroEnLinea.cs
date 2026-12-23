using System.Text.Json;
using FourLine.Contracts;
using FourLine.Domain.Games.ConnectFour;

namespace FourLine.Infrastructure.Partidas.Motores;

/// <summary>
/// Conecta el motor de Cuatro en Linea (HU-01 y HU-02) con PartidaService.
/// </summary>
public sealed class MotorCuatroEnLinea : IMotorJuego
{
    public string Tipo => TiposJuego.CuatroEnLinea;

    public IReadOnlyDictionary<string, int> Parametros { get; } = new Dictionary<string, int>
    {
        ["filas"] = ConnectFourBoard.Rows,
        ["columnas"] = ConnectFourBoard.Columns
    };

    public string CrearTablero() => TableroJson.Vacio();

    public JugadaMotor Jugar(string tablero, int posicion, JugadaRequest solicitud, DateTime ahora)
    {
        var motor = new ConnectFourBoard(TableroJson.Leer(tablero), posicion);

        if (!motor.TryPlay(posicion, solicitud.Columna, out int fila))
            return JugadaMotor.Rechazada("Columna llena o inexistente.");

        return new JugadaMotor(
            null,
            TableroJson.Serializar(motor.GetState()),
            motor.IsFinished ? null : motor.CurrentPlayer,
            JsonSerializer.Serialize(new { columna = solicitud.Columna, fila }),
            motor.IsFinished,
            motor.Winner);
    }

    public EstadoPartidaDto Publicar(EstadoPartidaDto estado, string tablero, DateTime ahora)
    {
        var celdas = TableroJson.Leer(tablero);

        if (estado.Estado != EstadosPartida.Finalizada)
            return estado with { Tablero = celdas };

        var motor = new ConnectFourBoard(celdas, estado.TurnoPosicion);

        return estado with
        {
            Tablero = celdas,
            GanadorPosicion = motor.Winner,
            Empate = motor.IsDraw
        };
    }
}
