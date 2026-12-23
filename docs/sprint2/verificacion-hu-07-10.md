# Sprint 2 · Verificación de HU-07 a HU-10

Responsable: Jimena Pérez

| Historia | Dónde está | Criterios |
|---|---|---|
| HU-07 Inicio de Memoria | `MemoryDeck`, `MemoryBoard`, `MotorMemoria`, `POST /api/sesiones?juego=MEMORIA`, `MemoryBoardView` | CA-07.1 y CA-07.2 |
| HU-08 Selección y comparación | `MemoryBoard.TrySelect`, `POST /api/partidas/{id}/jugadas` (campo `carta`), `POST /api/partidas/{id}/resolver` | CA-08.1 a CA-08.3 |
| HU-09 Resultado de Memoria | `MemoryBoard.Winner` / `IsDraw`, tabla `resultado`, marcador final | CA-09.1 y CA-09.2 |
| HU-10 Múltiples partidas | `PUT /api/sesiones/{codigo}/plan`, `EditorPlan` en la sala | CA-10.1 y CA-10.2 |

## Decisiones

- **Cartas ocultas:** la distribución se guarda solo en `estado_partida.tablero`. El cliente recibe `valor` únicamente de cartas visibles o emparejadas.
- **Cartas diferentes:** se muestran 2 segundos. El cliente pide ocultarlas y el servidor decide si ya pasó el tiempo; el cambio se aplica una sola vez.
- **Plan:** son las partidas `PENDIENTE` de la sesión, numeradas en orden. No hay migración nueva. Máximo propuesto: 20 partidas por sesión.
- **Motores:** `IMotorJuego` y `RegistroMotores` permiten que sesiones y partidas usen el mismo flujo en ambos juegos.

## Lo que sigue con HU-11

El plan se guarda completo, pero al terminar la primera partida `PartidaService.RegistrarFin` todavía marca la sesión como `FINALIZADA`. HU-11 agrega el paso a la siguiente partida `PENDIENTE`, la alternancia del primer turno (`SesionService.IniciarPartida`) y el total de partidas en el tablero (`TotalGames`).

## Pruebas

```powershell
dotnet test tests/FourLine.Domain.Tests
dotnet test tests/FourLine.Infrastructure.Tests
```

Resultado del 23 dic 2026: 36 y 67 pruebas aprobadas.

Con PostgreSQL 16 local y dos navegadores (uno con tamaño de celular):

- Partida de Memoria completa, con el mismo turno y ganador en ambos.
- 60 respuestas de Memoria revisadas: ninguna reveló una carta oculta.
- 4 selecciones simultáneas: se aplicó una. 4 solicitudes simultáneas de ocultar: cambió el turno una vez.
- Cambiar el plan borró la confirmación del rival, y la cantidad 1.5 se rechazó.

![Cartas ocultas](hu-07-cartas-ocultas.png)
![Selección en celular](hu-08-celular.png)
![Resultado](hu-09-resultado.png)
![Plan](hu-10-plan.png)

## Pendiente

- Probar en el APK Android y contra Supabase.
