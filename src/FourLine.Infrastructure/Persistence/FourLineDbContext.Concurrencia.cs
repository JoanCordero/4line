using FourLine.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FourLine.Infrastructure.Persistence;

public partial class FourLineDbContext
{
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        // HU-04: la version del estado es el token de concurrencia.
        // Si dos solicitudes leen la misma version, solo la primera
        // puede guardar; la segunda recibe DbUpdateConcurrencyException.
        modelBuilder.Entity<EstadoPartidum>()
            .Property(e => e.Version)
            .IsConcurrencyToken();
    }
}
