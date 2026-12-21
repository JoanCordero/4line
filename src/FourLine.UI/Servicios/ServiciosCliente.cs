using Microsoft.Extensions.DependencyInjection;

namespace FourLine.UI.Servicios;

public static class ServiciosCliente
{
    /// <summary>
    /// Registra los servicios de cliente de 4LINE. urlApi es la direccion
    /// HTTPS de FourLine.Api (por ejemplo https://localhost:7052/).
    /// </summary>
    public static IServiceCollection AddFourLineCliente(this IServiceCollection services, string urlApi)
    {
        if (!urlApi.EndsWith('/'))
            urlApi += "/";

        services.AddHttpClient(ApiCliente.NombreHttpClient, c => c.BaseAddress = new Uri(urlApi));
        services.AddSingleton<JugadorActual>();
        services.AddScoped<ApiCliente>();
        services.AddTransient<SincronizacionCliente>();

        return services;
    }
}
