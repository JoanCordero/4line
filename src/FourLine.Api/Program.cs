using Microsoft.EntityFrameworkCore;
using FourLine.Api.Endpoints;
using FourLine.Api.Hubs;
using FourLine.Contracts;
using FourLine.Infrastructure.Partidas;
using FourLine.Infrastructure.Partidas.Motores;
using FourLine.Infrastructure.Persistence;
using FourLine.Infrastructure.Sesiones;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddDbContext<FourLineDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("FourLineDb")
    )
);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(RegistroMotores.PorDefecto);
builder.Services.AddScoped<SesionService>();
builder.Services.AddScoped<PartidaService>();
builder.Services.AddSignalR();

// El cliente web (Blazor WASM) corre en otro origen que la API.
// Los origenes permitidos se configuran en FourLine:OrigenesCliente.
const string PoliticaClientes = "Clientes4Line";
var origenes = builder.Configuration
    .GetSection("FourLine:OrigenesCliente")
    .Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    options.AddPolicy(PoliticaClientes, policy =>
    {
        if (builder.Environment.IsDevelopment())
            policy.SetIsOriginAllowed(_ => true);
        else
            policy.WithOrigins(origenes);

        policy.AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseCors(PoliticaClientes);

app.UseAuthorization();

app.MapControllers();

// HU-04 a HU-08 y HU-10
app.MapJuegoEndpoints();
app.MapHub<JuegoHub>(SincronizacionHub.Ruta);


if (app.Environment.IsDevelopment())
{
    app.MapGet("/api/health/db", async (FourLineDbContext db) =>
    {
        var conectado = await db.Database.CanConnectAsync();

        if (!conectado)
        {
            return Results.StatusCode(503);
        }

        return Results.Ok(new
        {
            conectado = true,
            mensaje = "Conexion con PostgreSQL exitosa"
        });
    });
}

if (app.Environment.IsDevelopment())
{
    app.MapPost("/api/dev/prueba-persistencia",
        async (FourLineDbContext db) =>
        {
            await using var transaction =
                await db.Database.BeginTransactionAsync();

            var filas = await db.Database.ExecuteSqlRawAsync("""
                WITH estado AS (
                    SELECT id_partida, id_sesion
                    FROM fourline.estado_partida
                    WHERE id_partida =
                        '00000000-0000-4000-8000-000000000006'
                    AND version = 0
                    AND id_participante_turno =
                        '00000000-0000-4000-8000-000000000004'
                    FOR UPDATE
                ),
                nueva_jugada AS (
                    INSERT INTO fourline.jugada (
                        id_accion,
                        id_partida,
                        id_sesion,
                        id_participante,
                        numero_jugada,
                        accion
                    )
                    SELECT
                        '00000000-0000-4000-8000-000000000007',
                        id_partida,
                        id_sesion,
                        '00000000-0000-4000-8000-000000000004',
                        1,
                        jsonb_build_object('columna', 3)
                    FROM estado
                    ON CONFLICT (id_accion) DO NOTHING
                    RETURNING id_partida
                )
                UPDATE fourline.estado_partida e
                SET tablero = jsonb_set(
                        e.tablero, ARRAY['5','2'], '1'::jsonb
                    ),
                    version = e.version + 1,
                    id_participante_turno =
                        '00000000-0000-4000-8000-000000000005',
                    fecha_actualizacion = CURRENT_TIMESTAMP
                FROM nueva_jugada n
                WHERE e.id_partida = n.id_partida;
                """);

            await transaction.CommitAsync();

            return Results.Ok(new
            {
                aplicada = filas == 1
            });
        });

    app.MapGet("/api/dev/prueba-persistencia",
        async (FourLineDbContext db) =>
        {
            var estado = await db.Database
                .SqlQueryRaw<string>("""
                    SELECT jsonb_build_object(
                        'version', e.version,
                        'turno', e.id_participante_turno,
                        'tablero', e.tablero,
                        'jugadas', (
                            SELECT count(*)
                            FROM fourline.jugada j
                            WHERE j.id_partida = e.id_partida
                        )
                    )::text AS "Value"
                    FROM fourline.estado_partida e
                    WHERE e.id_partida =
                        '00000000-0000-4000-8000-000000000006'
                    """)
                .SingleOrDefaultAsync();

            if (estado is null)
                return Results.NotFound();

            return Results.Content(estado, "application/json");
        });
}

app.Run();
