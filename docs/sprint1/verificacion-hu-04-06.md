# Sprint 1 · HU-04, HU-05 y HU-06 (Jimena)

Guía para revisar y verificar las historias de sesión y sincronización en línea.

## Qué se implementó

| Historia | Implementación | Criterios |
|---|---|---|
| HU-05 Creación de sesión básica | `POST /api/sesiones`, `GET /api/sesiones/{codigo}`, `SesionService.CrearAsync`, página `/` (Crear sala) y `/sala/{codigo}` | CA-05.1 sala guardada con el creador en la plaza 1, una plaza libre y código único de 6 caracteres. CA-05.2 queda `EN_ESPERA` hasta tener dos jugadores confirmados. |
| HU-06 Ingreso por código y confirmación | `POST /api/sesiones/{codigo}/unirse`, `POST /api/sesiones/{codigo}/confirmar`, página `/` (Ingresar con código) y sala de espera | CA-06.1 el segundo jugador entra y ambos ven participantes y parámetros. CA-06.2 no se admite un tercero ni se inicia con menos de dos; al confirmar ambos se crea la partida 1 con tablero vacío. |
| HU-04 Validación y sincronización en línea | `GET /api/partidas/{id}`, `POST /api/partidas/{id}/jugadas`, `PartidaService`, hub SignalR `/hubs/juego`, página `/partida/{id}` | CA-04.1 a CA-04.4 (ver abajo). |

### Cómo cumple HU-04

- **CA-04.1** La jugada se valida con el motor de Joan (`ConnectFourBoard`) en el servidor y se guarda en una transacción junto con el nuevo estado (`version + 1`, turno del rival). La respuesta trae el estado y el turno.
- **CA-04.2** Cada jugada lleva `idAccion` (lo genera el cliente) y la `version` que el cliente veía.
  - Mismo `idAccion` repetido → `Repetida`, sin cambios.
  - Versión vieja → `EstadoDesactualizado` + estado vigente.
  - Fuera de turno → `FueraDeTurno` + estado vigente.
  - Columna llena o inexistente → `Invalida`.
  - En PostgreSQL la fila de `estado_partida` se bloquea (`FOR UPDATE`) y `version` es token de concurrencia; además `jugada.id_accion` es `UNIQUE`. Dos solicitudes simultáneas nunca aplican dos cambios.
- **CA-04.3** Después de guardar, la API avisa por SignalR (`PartidaActualizada`) a los dos jugadores. El cliente siempre adopta el estado del servidor; no decide el resultado.
- **CA-04.4** SignalR solo avisa. El cliente vuelve a pedir el estado por HTTP. Al reconectar, el cliente vuelve a llamar `SeguirPartida` (el servidor revalida que pertenece a la partida) y recarga el estado.
- Si la red falla al enviar, el cliente reintenta con el **mismo** `idAccion`, así que repetir una jugada no duplica el movimiento.

### Identidades de prueba (solo Sprint 1)

La meta del Sprint 1 pide dos identidades de prueba restringidas al entorno de desarrollo. El cliente envía `X-Jugador-Id` con el id de `Joan-Test` o `Jimena-Test` (datos de `docs/database/seed_test.sql`). Solo funciona con `FourLine:PermitirIdentidadesPrueba = true`, que está activo en `appsettings.Development.json` y apagado en `appsettings.json`. HU-19 lo reemplaza por Supabase Auth.

Para el servidor HTTPS de prueba hay que activarlo con la variable de entorno `FourLine__PermitirIdentidadesPrueba=true` y poner el origen de la web en `FourLine__OrigenesCliente__0=https://...`.

## Pruebas automáticas

```powershell
dotnet test tests/FourLine.Infrastructure.Tests
dotnet test tests/FourLine.Domain.Tests
```

`FourLine.Infrastructure.Tests` agrega 29 pruebas (EF Core InMemory): creación de sala, código único, unirse, tercer jugador, confirmaciones, jugada válida, **jugada repetida sin duplicar**, fuera de turno, versión vieja, columna inválida o llena, jugador ajeno, victoria con resultados y rechazo de jugadas después de terminar.

## Verificación realizada (21 dic 2026)

Contra PostgreSQL 16 local con la migración `20261218102650_initial_schema.sql` y los datos de prueba:

- 5 envíos **simultáneos** con el mismo `idAccion`: 1 `Aplicada`, 4 `Repetida`; 1 sola fila en `jugada`.
- 2 jugadas **distintas simultáneas** sobre la misma versión: 1 aplicada (200), 1 rechazada (409 `EstadoDesactualizado`).
- Navegador contra navegador (dos sesiones de Chromium): crear sala, unirse con el código en minúsculas, la sala del creador se actualiza sola, ambos confirman, se juega hasta la victoria y **las dos pantallas muestran el mismo turno y el mismo ganador** sin recargar.

![Sala de espera](hu-06-sala-de-espera.png)
![Partida sincronizada](hu-04-partida-sincronizada.png)

## Pendiente de verificar con el equipo (requiere sus equipos)

1. **API contra Supabase**: configurar el User Secret `ConnectionStrings:FourLineDb` (ver README) y correr `dotnet run --project src/FourLine.Api --launch-profile https`. Probar con `src/FourLine.Api/Sesiones.http`.
2. **Web**: `dotnet run --project src/FourLine.Web`. La dirección de la API está en `src/FourLine.Web/wwwroot/appsettings.json` (`ApiBaseUrl`).
3. **APK Android** (.NET 11 + workload MAUI): la dirección de la API está en `src/FourLine.Mobile/ConfiguracionApi.cs`. En el emulador, `https://10.0.2.2:7052/` apunta a la computadora. Para el servidor publicado, cambiarla por su URL HTTPS. Compilar con el comando del README.
4. **Meta del Sprint 1**: jugar una partida completa entre el navegador y el APK en redes distintas, comprobar el mismo turno y resultado, y repetir una jugada (por ejemplo, cortar la red justo al tocar una columna) para ver que no se duplica.
5. Registrar el prototipo del tablero y las capturas como evidencia en Jira.
