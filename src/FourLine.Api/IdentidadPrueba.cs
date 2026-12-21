using FourLine.Contracts;
using Microsoft.AspNetCore.SignalR;

namespace FourLine.Api;

/// <summary>
/// Sprint 1: dos identidades de prueba restringidas al entorno de desarrollo
/// (ver Escala de Puntos, meta del Sprint 1). El cliente envia el id del
/// jugador en el encabezado X-Jugador-Id. HU-19 lo reemplaza por el JWT de
/// Supabase Auth y la opcion FourLine:PermitirIdentidadesPrueba se apaga.
/// </summary>
public static class IdentidadPrueba
{
    public const string ParametroHub = "jugador";

    public static bool Permitida(IConfiguration config)
    {
        return config.GetValue("FourLine:PermitirIdentidadesPrueba", false);
    }

    public static Guid? DesdeHttp(HttpContext http)
    {
        var config = http.RequestServices.GetRequiredService<IConfiguration>();

        if (!Permitida(config))
            return null;

        return Guid.TryParse(http.Request.Headers[EncabezadosApi.Jugador], out var id) ? id : null;
    }

    public static Guid? DesdeHub(HubCallerContext contexto)
    {
        var http = contexto.GetHttpContext();

        if (http is null)
            return null;

        var config = http.RequestServices.GetRequiredService<IConfiguration>();

        if (!Permitida(config))
            return null;

        return Guid.TryParse(http.Request.Query[ParametroHub], out var id) ? id : null;
    }
}
