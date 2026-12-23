namespace FourLine.Infrastructure.Partidas.Motores;

/// <summary>
/// Motores habilitados. Para agregar un juego se registra su motor aqui.
/// </summary>
public sealed class RegistroMotores
{
    public static readonly RegistroMotores PorDefecto = new(
        new MotorCuatroEnLinea(),
        new MotorMemoria());

    private readonly Dictionary<string, IMotorJuego> motores;

    public RegistroMotores(params IMotorJuego[] motores)
    {
        this.motores = motores.ToDictionary(m => m.Tipo);
    }

    public bool Contiene(string tipo) => motores.ContainsKey(tipo);

    public IMotorJuego Obtener(string tipo)
    {
        return motores.TryGetValue(tipo, out var motor)
            ? motor
            : throw new InvalidOperationException($"No hay un motor registrado para {tipo}");
    }
}
