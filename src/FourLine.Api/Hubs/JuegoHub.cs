using FourLine.Contracts;
using FourLine.Infrastructure.Sesiones;
using Microsoft.AspNetCore.SignalR;

namespace FourLine.Api.Hubs;

/// <summary>
/// HU-06: SignalR anuncia cambios en la sala de espera (incorporacion y
/// confirmaciones). Los clientes vuelven a pedir la sesion por HTTP.
/// </summary>
public sealed class JuegoHub : Hub
{
    public static string GrupoSesion(string codigo) => $"sesion-{SesionService.NormalizarCodigo(codigo)}";

    [HubMethodName(SincronizacionHub.MetodoSeguirSesion)]
    public Task SeguirSesion(string codigo)
    {
        return Groups.AddToGroupAsync(Context.ConnectionId, GrupoSesion(codigo));
    }
}
