namespace FourLine.Infrastructure;

public enum TipoError
{
    NoEncontrado,
    Invalido,
    Conflicto,
    Prohibido
}

/// <summary>
/// Error esperado de una regla de negocio. La API lo traduce a un codigo HTTP.
/// </summary>
public sealed class ReglaNegocioException : Exception
{
    public ReglaNegocioException(TipoError tipo, string codigo, string mensaje)
        : base(mensaje)
    {
        Tipo = tipo;
        Codigo = codigo;
    }

    public TipoError Tipo { get; }

    public string Codigo { get; }
}
