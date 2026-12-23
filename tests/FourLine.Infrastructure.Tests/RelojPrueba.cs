namespace FourLine.Infrastructure.Tests;

/// <summary>Reloj que solo avanza cuando la prueba lo pide.</summary>
public sealed class RelojPrueba : TimeProvider
{
    private DateTimeOffset ahora = DateTimeOffset.UtcNow;

    public override DateTimeOffset GetUtcNow() => ahora;

    public void Avanzar(TimeSpan tiempo) => ahora += tiempo;
}
