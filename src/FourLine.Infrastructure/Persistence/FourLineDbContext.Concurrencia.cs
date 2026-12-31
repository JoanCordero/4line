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

        var partida = modelBuilder.Entity<Partidum>();

        partida.Property(e => e.DecisionPosicion1)
            .HasColumnName("decision_posicion_1");

        partida.Property(e => e.DecisionPosicion2)
            .HasColumnName("decision_posicion_2");

        partida.Property(e => e.IdPartidaOrigen)
            .HasColumnName("id_partida_origen");

        partida.HasIndex(e => e.IdPartidaOrigen)
            .IsUnique();

        partida.HasOne<Partidum>()
            .WithMany()
            .HasForeignKey(e => new
            {
                e.IdSesion,
                e.IdPartidaOrigen
            })
            .HasPrincipalKey(e => new
            {
                e.IdSesion,
                e.IdPartida
            })
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("partida_origen_fk");


            modelBuilder.Entity<Participante>()
                .Property(e => e.SuspensionConfirmada)
                .HasColumnName("suspension_confirmada")
                .HasDefaultValue(false);
                
            modelBuilder.Entity<Participante>()
                .Property(e => e.ReanudacionConfirmada)
                .HasColumnName("reanudacion_confirmada")
                .HasDefaultValue(false);
            }
}
