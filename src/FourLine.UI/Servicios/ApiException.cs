using System.Net;

namespace FourLine.UI.Servicios;

public sealed class ApiException : Exception
{
    public ApiException(HttpStatusCode estado, string codigo, string mensaje)
        : base(mensaje)
    {
        Estado = estado;
        Codigo = codigo;
    }

    public HttpStatusCode Estado { get; }

    public string Codigo { get; }
}
