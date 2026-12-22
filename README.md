@'
# 4LINE - Salón de Juegos de Mesa

Proyecto académico del curso Diseño de Software del Instituto Tecnológico de Costa Rica, Campus San Carlos.

## Integrantes

- Joan Cordero
- Jimena Pérez

## Descripción del proyecto

4LINE es una plataforma multijugador de juegos de mesa que permite a dos personas participar en partidas desde un navegador web o una aplicación Android.

El proyecto contempla la implementación de Cuatro en Línea y Memoria, mediante una arquitectura modular que facilita la incorporación de nuevos juegos y la reutilización de componentes.

## Tecnologías

| Tecnología | Aplicación |
|---|---|
| C# | Lenguaje de programación |
| ASP.NET Core Web API | Servicios del servidor |
| Blazor WebAssembly | Aplicación web |
| .NET MAUI Blazor Hybrid | Aplicación Android |
| Razor Class Library | Componentes visuales compartidos |
| PostgreSQL y Supabase | Persistencia de datos |
| Entity Framework Core y Npgsql | Acceso a la base de datos |
| SignalR | Sincronización multijugador |
| xUnit | Pruebas unitarias |
| Git y GitHub | Control de versiones |

Los proyectos principales utilizan .NET 10. El cliente Android utiliza provisionalmente .NET 11 debido a las herramientas MAUI instaladas durante el desarrollo.

## Arquitectura

```mermaid
flowchart TD
    WEB[Blazor WebAssembly] --> UI[Componentes Razor]
    MOBILE[MAUI Android] --> UI
    UI --> API[ASP.NET Core Web API]
    API --> DOMAIN[Motor de juego]
    API --> INF[Infraestructura - EF Core]
    INF --> DB[Supabase PostgreSQL]
```

La arquitectura separa las interfaces gráficas, las reglas del juego y el acceso a los datos. El servidor será responsable de validar las acciones y mantener el estado confirmado de cada partida.

## Estructura del repositorio

```text
4line/
├── src/
│   ├── FourLine.Api/
│   ├── FourLine.Domain/
│   ├── FourLine.Infrastructure/
│   ├── FourLine.UI/
│   ├── FourLine.Web/
│   └── FourLine.Mobile/
├── tests/
│   └── FourLine.Domain.Tests/
├── supabase/
│   └── migrations/
├── docs/
├── FourLine.sln
└── README.md
```

## Sprint 1

| ID | Historia | Responsable |
|---|---|---|
| HT-01 | Diseño e integración de PostgreSQL | Joan |
| HU-01 | Colocación de fichas y turnos | Joan |
| HU-02 | Detección de victoria y empate | Joan |
| HU-03 | Tablero multiplataforma | Joan |
| HU-04 | Validación y sincronización en línea | Jimena |
| HU-05 | Creación de sesiones | Jimena |
| HU-06 | Ingreso por código y confirmación | Jimena |

Actualmente se encuentra implementado el motor de Cuatro en Línea, la infraestructura de persistencia y el componente visual compartido entre la aplicación web y Android.

Las historias de Jimena agregan la creación de salas con código (HU-05), el ingreso por código con confirmación (HU-06) y la validación de jugadas en el servidor con sincronización por SignalR (HU-04). La guía de verificación está en [docs/sprint1/verificacion-hu-04-06.md](docs/sprint1/verificacion-hu-04-06.md).

## Instalación

### Requisitos

- Git.
- SDK de .NET 11 y runtime de .NET 10.
- Node.js.
- Proyecto de desarrollo en Supabase.
- Herramientas de desarrollo .NET MAUI y Android SDK para generar el APK.

Se recomienda utilizar una ruta de almacenamiento sin tildes ni caracteres especiales.

### Clonar el repositorio

```powershell
git clone -b HU-03 https://github.com/JoanCordero/4line.git
cd 4line
dotnet tool restore
```

Mientras se integran las historias del primer Sprint, HU-03 contiene el código acumulado del desarrollo. Posteriormente se utilizará la rama main.

### Configurar la base de datos

Vincular un proyecto de desarrollo en Supabase y aplicar las migraciones:

```powershell
npx supabase login
npx supabase link --project-ref TU_PROJECT_ID
npx supabase db push --remote --dry-run
npx supabase db push --remote
```

La cadena de conexión debe configurarse mediante User Secrets:

```powershell
dotnet user-secrets set "ConnectionStrings:FourLineDb" "TU_CADENA_DE_CONEXION" --project src/FourLine.Api
```

No almacenar credenciales ni claves privadas en el repositorio.

## Ejecución

### API

```powershell
dotnet run --project src/FourLine.Api
```

### Aplicación web

```powershell
dotnet run --project src/FourLine.Web
```

Abrir la dirección indicada por la consola y acceder a la ruta `/tablero`.

### Aplicación Android

```powershell
dotnet build src/FourLine.Mobile/FourLine.Mobile.csproj -t:SignAndroidPackage -f net11.0-android -c Debug -p:AndroidPackageFormats=apk -p:EmbedAssembliesIntoApk=true -m:1
```

El APK firmado se genera dentro de:

```text
src/FourLine.Mobile/bin/Debug/net11.0-android/
```

## Pruebas unitarias

Para ejecutar las pruebas del motor de Cuatro en Línea:

```powershell
dotnet test tests/FourLine.Domain.Tests/FourLine.Domain.Tests.csproj
```

Las pruebas verifican:

- Inicialización del tablero.
- Colocación de fichas por gravedad.
- Alternancia de turnos.
- Columnas inválidas o llenas.
- Recuperación del estado de una partida.
- Victoria horizontal, vertical y diagonal.
- Empate.
- Bloqueo de jugadas después de finalizar.

Resultado del Sprint 1: 20 pruebas ejecutadas y 20 aprobadas, incluyendo una prueba de ejemplo de xUnit.

## Documentación

- [Modelo conceptual](docs/modelo-conceptual.md)
- [Migraciones PostgreSQL](supabase/migrations)
- [Datos de prueba](docs/database/seed_test.sql)

## Control de versiones

El proyecto utiliza una rama por historia de usuario o tarea técnica. Los cambios se integran mediante Pull Requests después de completar las pruebas y la revisión del código.

---

Instituto Tecnológico de Costa Rica - Diseño de Software - Verano 2026
'@ | Set-Content -Path .\README.md -Encoding UTF8
