New-Item -ItemType Directory -Path .\docs\database -Force

@'
-- HT-01: Datos de prueba
-- Proyecto: 4LINE
-- Responsable: Joan Cordero

BEGIN;

SET LOCAL search_path TO fourline, public;

-- Jugadores de prueba
INSERT INTO jugador (id_jugador, nombre_usuario)
VALUES
    ('00000000-0000-4000-8000-000000000001', 'Joan-Test'),
    ('00000000-0000-4000-8000-000000000002', 'Jimena-Test')
ON CONFLICT DO NOTHING;

-- Sesion de prueba
INSERT INTO sesion (id_sesion, cod_sesion, estado)
VALUES (
    '00000000-0000-4000-8000-000000000003',
    'THT001',
    'EN_CURSO'
)
ON CONFLICT DO NOTHING;

-- Participantes
INSERT INTO participante (
    id_participante,
    id_jugador,
    id_sesion,
    posicion,
    confirmado
)
VALUES
(
    '00000000-0000-4000-8000-000000000004',
    '00000000-0000-4000-8000-000000000001',
    '00000000-0000-4000-8000-000000000003',
    1,
    TRUE
),
(
    '00000000-0000-4000-8000-000000000005',
    '00000000-0000-4000-8000-000000000002',
    '00000000-0000-4000-8000-000000000003',
    2,
    TRUE
)
ON CONFLICT DO NOTHING;

-- Partida de Cuatro en Linea
INSERT INTO partida (
    id_partida,
    id_juego,
    id_sesion,
    numero_partida,
    fecha_inicio,
    estado,
    configuracion
)
SELECT
    '00000000-0000-4000-8000-000000000006',
    id_juego,
    '00000000-0000-4000-8000-000000000003',
    1,
    CURRENT_TIMESTAMP,
    'EN_CURSO',
    '{"filas":6,"columnas":7}'::jsonb
FROM juego
WHERE tipo = 'CUATRO_EN_LINEA'
ON CONFLICT DO NOTHING;

-- Estado inicial de la partida
INSERT INTO estado_partida (
    id_partida,
    id_sesion,
    id_participante_turno,
    tablero,
    version
)
VALUES (
    '00000000-0000-4000-8000-000000000006',
    '00000000-0000-4000-8000-000000000003',
    '00000000-0000-4000-8000-000000000004',
    '[
        [0,0,0,0,0,0,0],
        [0,0,0,0,0,0,0],
        [0,0,0,0,0,0,0],
        [0,0,0,0,0,0,0],
        [0,0,0,0,0,0,0],
        [0,0,0,0,0,0,0]
    ]'::jsonb,
    0
)
ON CONFLICT DO NOTHING;

COMMIT;
'@ | Set-Content -Path .\docs\database\seed_test.sql -Encoding UTF8