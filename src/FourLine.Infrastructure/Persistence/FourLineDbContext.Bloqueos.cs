using Microsoft.EntityFrameworkCore;

namespace FourLine.Infrastructure.Persistence;

/// <summary>
/// Bloqueos de fila hasta el fin de la transaccion (solo PostgreSQL).
/// Serializan incorporaciones o jugadas simultaneas sobre la misma fila.
/// </summary>
public partial class FourLineDbContext
{
    internal async Task BloquearSesionAsync(Guid idSesion, CancellationToken ct)
    {
        if (Database.IsNpgsql())
        {
            await Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM fourline.sesion WHERE id_sesion = {idSesion} FOR UPDATE",
                ct);
        }
    }

    internal async Task BloquearEstadoPartidaAsync(Guid idPartida, CancellationToken ct)
    {
        if (Database.IsNpgsql())
        {
            await Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM fourline.estado_partida WHERE id_partida = {idPartida} FOR UPDATE",
                ct);
        }
    }
}
