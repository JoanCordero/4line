using FourLine.Contracts;

namespace FourLine.UI.Servicios;

/// <summary>
/// Identidad de prueba elegida en este dispositivo (Sprint 1).
/// HU-19 la reemplaza por la sesion de Supabase Auth.
/// </summary>
public sealed class JugadorActual
{
    public JugadorDto? Jugador { get; private set; }

    public bool Elegido => Jugador is not null;

    public event Action? Cambio;

    public void Elegir(JugadorDto jugador)
    {
        Jugador = jugador;
        Cambio?.Invoke();
    }
}
