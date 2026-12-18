using System;
using System.Collections.Generic;
using FourLine.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FourLine.Infrastructure.Persistence;

public partial class FourLineDbContext : DbContext
{
    public FourLineDbContext(DbContextOptions<FourLineDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<EstadoPartidum> EstadoPartida { get; set; }

    public virtual DbSet<Juego> Juegos { get; set; }

    public virtual DbSet<Jugador> Jugadors { get; set; }

    public virtual DbSet<Jugadum> Jugada { get; set; }

    public virtual DbSet<Participante> Participantes { get; set; }

    public virtual DbSet<Partidum> Partida { get; set; }

    public virtual DbSet<Resultado> Resultados { get; set; }

    public virtual DbSet<Sesion> Sesions { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasPostgresEnum("auth", "aal_level", new[] { "aal1", "aal2", "aal3" })
            .HasPostgresEnum("auth", "code_challenge_method", new[] { "s256", "plain" })
            .HasPostgresEnum("auth", "factor_status", new[] { "unverified", "verified" })
            .HasPostgresEnum("auth", "factor_type", new[] { "totp", "webauthn", "phone", "recovery_code" })
            .HasPostgresEnum("auth", "oauth_authorization_status", new[] { "pending", "approved", "denied", "expired" })
            .HasPostgresEnum("auth", "oauth_client_type", new[] { "public", "confidential" })
            .HasPostgresEnum("auth", "oauth_registration_type", new[] { "dynamic", "manual" })
            .HasPostgresEnum("auth", "oauth_response_type", new[] { "code" })
            .HasPostgresEnum("auth", "one_time_token_type", new[] { "confirmation_token", "reauthentication_token", "recovery_token", "email_change_token_new", "email_change_token_current", "phone_change_token" })
            .HasPostgresEnum("realtime", "action", new[] { "INSERT", "UPDATE", "DELETE", "TRUNCATE", "ERROR" })
            .HasPostgresEnum("realtime", "equality_op", new[] { "eq", "neq", "lt", "lte", "gt", "gte", "in", "like", "ilike", "is", "match", "imatch", "isdistinct" })
            .HasPostgresEnum("storage", "buckettype", new[] { "STANDARD", "ANALYTICS", "VECTOR" })
            .HasPostgresExtension("extensions", "pg_stat_statements")
            .HasPostgresExtension("extensions", "pgcrypto")
            .HasPostgresExtension("extensions", "uuid-ossp")
            .HasPostgresExtension("vault", "supabase_vault");

        modelBuilder.Entity<EstadoPartidum>(entity =>
        {
            entity.HasKey(e => e.IdPartida).HasName("estado_partida_pkey");

            entity.ToTable("estado_partida", "fourline");

            entity.Property(e => e.IdPartida)
                .ValueGeneratedNever()
                .HasColumnName("id_partida");
            entity.Property(e => e.FechaActualizacion)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnName("fecha_actualizacion");
            entity.Property(e => e.IdParticipanteTurno).HasColumnName("id_participante_turno");
            entity.Property(e => e.IdSesion).HasColumnName("id_sesion");
            entity.Property(e => e.Tablero)
                .HasColumnType("jsonb")
                .HasColumnName("tablero");
            entity.Property(e => e.Version).HasColumnName("version");

            entity.HasOne(d => d.Participante).WithMany(p => p.EstadoPartida)
                .HasPrincipalKey(p => new { p.IdSesion, p.IdParticipante })
                .HasForeignKey(d => new { d.IdSesion, d.IdParticipanteTurno })
                .HasConstraintName("estado_partida_id_sesion_id_participante_turno_fkey");

            entity.HasOne(d => d.Partidum).WithMany(p => p.EstadoPartida)
                .HasPrincipalKey(p => new { p.IdSesion, p.IdPartida })
                .HasForeignKey(d => new { d.IdSesion, d.IdPartida })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("estado_partida_id_sesion_id_partida_fkey");
        });

        modelBuilder.Entity<Juego>(entity =>
        {
            entity.HasKey(e => e.IdJuego).HasName("juego_pkey");

            entity.ToTable("juego", "fourline");

            entity.HasIndex(e => e.Tipo, "juego_tipo_key").IsUnique();

            entity.Property(e => e.IdJuego).HasColumnName("id_juego");
            entity.Property(e => e.CantidadJugadores)
                .HasDefaultValue((short)2)
                .HasColumnName("cantidad_jugadores");
            entity.Property(e => e.Tipo).HasColumnName("tipo");
        });

        modelBuilder.Entity<Jugador>(entity =>
        {
            entity.HasKey(e => e.IdJugador).HasName("jugador_pkey");

            entity.ToTable("jugador", "fourline");

            entity.Property(e => e.IdJugador)
                .HasDefaultValueSql("gen_random_uuid()")
                .HasColumnName("id_jugador");
            entity.Property(e => e.FechaRegistro)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnName("fecha_registro");
            entity.Property(e => e.NombreUsuario).HasColumnName("nombre_usuario");
        });

        modelBuilder.Entity<Jugadum>(entity =>
        {
            entity.HasKey(e => e.IdJugada).HasName("jugada_pkey");

            entity.ToTable("jugada", "fourline");

            entity.HasIndex(e => e.IdAccion, "jugada_id_accion_key").IsUnique();

            entity.HasIndex(e => new { e.IdPartida, e.NumeroJugada }, "jugada_id_partida_numero_jugada_key").IsUnique();

            entity.Property(e => e.IdJugada)
                .HasDefaultValueSql("gen_random_uuid()")
                .HasColumnName("id_jugada");
            entity.Property(e => e.Accion)
                .HasColumnType("jsonb")
                .HasColumnName("accion");
            entity.Property(e => e.FechaJugada)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnName("fecha_jugada");
            entity.Property(e => e.IdAccion).HasColumnName("id_accion");
            entity.Property(e => e.IdParticipante).HasColumnName("id_participante");
            entity.Property(e => e.IdPartida).HasColumnName("id_partida");
            entity.Property(e => e.IdSesion).HasColumnName("id_sesion");
            entity.Property(e => e.NumeroJugada).HasColumnName("numero_jugada");

            entity.HasOne(d => d.Participante).WithMany(p => p.Jugada)
                .HasPrincipalKey(p => new { p.IdSesion, p.IdParticipante })
                .HasForeignKey(d => new { d.IdSesion, d.IdParticipante })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("jugada_id_sesion_id_participante_fkey");

            entity.HasOne(d => d.Partidum).WithMany(p => p.Jugada)
                .HasPrincipalKey(p => new { p.IdSesion, p.IdPartida })
                .HasForeignKey(d => new { d.IdSesion, d.IdPartida })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("jugada_id_sesion_id_partida_fkey");
        });

        modelBuilder.Entity<Participante>(entity =>
        {
            entity.HasKey(e => e.IdParticipante).HasName("participante_pkey");

            entity.ToTable("participante", "fourline");

            entity.HasIndex(e => new { e.IdSesion, e.IdJugador }, "participante_id_sesion_id_jugador_key").IsUnique();

            entity.HasIndex(e => new { e.IdSesion, e.IdParticipante }, "participante_id_sesion_id_participante_key").IsUnique();

            entity.HasIndex(e => new { e.IdSesion, e.Posicion }, "participante_id_sesion_posicion_key").IsUnique();

            entity.Property(e => e.IdParticipante)
                .HasDefaultValueSql("gen_random_uuid()")
                .HasColumnName("id_participante");
            entity.Property(e => e.Confirmado).HasColumnName("confirmado");
            entity.Property(e => e.IdJugador).HasColumnName("id_jugador");
            entity.Property(e => e.IdSesion).HasColumnName("id_sesion");
            entity.Property(e => e.Posicion).HasColumnName("posicion");

            entity.HasOne(d => d.IdJugadorNavigation).WithMany(p => p.Participantes)
                .HasForeignKey(d => d.IdJugador)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("participante_id_jugador_fkey");

            entity.HasOne(d => d.IdSesionNavigation).WithMany(p => p.Participantes)
                .HasForeignKey(d => d.IdSesion)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("participante_id_sesion_fkey");
        });

        modelBuilder.Entity<Partidum>(entity =>
        {
            entity.HasKey(e => e.IdPartida).HasName("partida_pkey");

            entity.ToTable("partida", "fourline");

            entity.HasIndex(e => new { e.IdSesion, e.IdPartida }, "partida_id_sesion_id_partida_key").IsUnique();

            entity.HasIndex(e => new { e.IdSesion, e.NumeroPartida }, "partida_id_sesion_numero_partida_key").IsUnique();

            entity.Property(e => e.IdPartida)
                .HasDefaultValueSql("gen_random_uuid()")
                .HasColumnName("id_partida");
            entity.Property(e => e.Configuracion)
                .HasDefaultValueSql("'{}'::jsonb")
                .HasColumnType("jsonb")
                .HasColumnName("configuracion");
            entity.Property(e => e.Estado)
                .HasDefaultValueSql("'PENDIENTE'::text")
                .HasColumnName("estado");
            entity.Property(e => e.FechaFin).HasColumnName("fecha_fin");
            entity.Property(e => e.FechaInicio).HasColumnName("fecha_inicio");
            entity.Property(e => e.IdJuego).HasColumnName("id_juego");
            entity.Property(e => e.IdSesion).HasColumnName("id_sesion");
            entity.Property(e => e.NumeroPartida).HasColumnName("numero_partida");

            entity.HasOne(d => d.IdJuegoNavigation).WithMany(p => p.Partida)
                .HasForeignKey(d => d.IdJuego)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("partida_id_juego_fkey");

            entity.HasOne(d => d.IdSesionNavigation).WithMany(p => p.Partida)
                .HasForeignKey(d => d.IdSesion)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("partida_id_sesion_fkey");
        });

        modelBuilder.Entity<Resultado>(entity =>
        {
            entity.HasKey(e => e.IdResultado).HasName("resultado_pkey");

            entity.ToTable("resultado", "fourline");

            entity.HasIndex(e => new { e.IdPartida, e.IdParticipante }, "resultado_id_partida_id_participante_key").IsUnique();

            entity.Property(e => e.IdResultado)
                .HasDefaultValueSql("gen_random_uuid()")
                .HasColumnName("id_resultado");
            entity.Property(e => e.IdParticipante).HasColumnName("id_participante");
            entity.Property(e => e.IdPartida).HasColumnName("id_partida");
            entity.Property(e => e.IdSesion).HasColumnName("id_sesion");
            entity.Property(e => e.Resultado1).HasColumnName("resultado");

            entity.HasOne(d => d.Participante).WithMany(p => p.Resultados)
                .HasPrincipalKey(p => new { p.IdSesion, p.IdParticipante })
                .HasForeignKey(d => new { d.IdSesion, d.IdParticipante })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("resultado_id_sesion_id_participante_fkey");

            entity.HasOne(d => d.Partidum).WithMany(p => p.Resultados)
                .HasPrincipalKey(p => new { p.IdSesion, p.IdPartida })
                .HasForeignKey(d => new { d.IdSesion, d.IdPartida })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("resultado_id_sesion_id_partida_fkey");
        });

        modelBuilder.Entity<Sesion>(entity =>
        {
            entity.HasKey(e => e.IdSesion).HasName("sesion_pkey");

            entity.ToTable("sesion", "fourline");

            entity.HasIndex(e => e.CodSesion, "sesion_cod_sesion_key").IsUnique();

            entity.Property(e => e.IdSesion)
                .HasDefaultValueSql("gen_random_uuid()")
                .HasColumnName("id_sesion");
            entity.Property(e => e.CodSesion)
                .HasMaxLength(6)
                .HasColumnName("cod_sesion");
            entity.Property(e => e.Estado)
                .HasDefaultValueSql("'EN_ESPERA'::text")
                .HasColumnName("estado");
            entity.Property(e => e.FechaCreacion)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnName("fecha_creacion");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
