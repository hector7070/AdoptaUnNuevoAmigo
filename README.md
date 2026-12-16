# Adopta Un Nuevo Amigo — Sistema de Adopción y Seguimiento de Mascotas

Aplicación web desarrollada en **ASP.NET Core (.NET 10)** para la gestión integral de un refugio animal: expediente médico, carnet de vacunación, proceso de solicitud de adopción con visita domiciliaria, seguimiento post-adopción a 30/60/90 días, alertas automáticas en segundo plano, exportación de reportes CSV y modelo predictivo de compatibilidad con **ML.NET**.

> Curso **SC-701: Programación Avanzada en Web (Grupo 1)** — Universidad Fidélitas.

---

## 1. Descripción y Alcance

El sistema centraliza la operación del refugio con trazabilidad completa y dos máquinas de estados sincronizadas atómicamente (`SolicitudAdopcion` y `Animal`):

- **Portal público:** Catálogo de mascotas disponibles con filtros por especie, búsqueda y ordenamiento, ficha detallada de cada mascota y formulario público de solicitud de adopción con autocompletado de identidad vía **TSE**.
- **Panel de Voluntarios (`/voluntario`):** Agenda de visitas domiciliarias pendientes, registro de hitos post-adopción (30, 60 y 90 días) e historial filtrado.
- **Panel Administrativo y Clínico (`/admin/*`):** Bandeja de solicitudes (con puntaje ML.NET y bitácora de auditoría), inventario de animales, historial médico (vacunas y consultas veterinarias), alertas operativas, reportes descargables en CSV y gestión de usuarios/roles.

---

## 2. Arquitectura y Estructura de la Solución

La solución separa el backend REST (`AdopcionAPI`) del cliente web MVC + Inertia/React (`AdopcionWeb`), el cual **no referencia** la capa `Abstracciones` ni `DA` (se comunica exclusivamente vía HTTP tipado con `IHttpClientFactory` y contratos propios en `AdopcionWeb/Contratos/`).

```text
AdoptaUnNuevoAmigo/
├── .github/workflows/ci.yml        # CI en GitHub Actions (restore, build, dotnet test)
├── README.md                       # Documentación principal del proyecto
├── DECISIONES.md                   # Registro de decisiones arquitectónicas (ADR)
├── docs/DIAGRAMA_ER.md             # Diagrama Entidad-Relación actualizado (Mermaid)
├── scripts/empaquetar-entrega.ps1  # Empaquetado limpio .zip sin bin/obj/node_modules
└── AdopcionAPI/
    ├── AdopcionAPI.slnx            # Solución completa (API + Web + Pruebas)
    ├── AdopcionWeb.slnx            # Solución independiente para el cliente Web
    ├── AdopcionAPI.slnLaunch       # Perfil "API + Web" en Visual Studio
    ├── Abstracciones/              # Entidades, enums, DTOs, excepciones e interfaces
    ├── DA/                         # EF Core 10, DbContexts, configuraciones Fluent API, migraciones y seeders
    ├── Flujo/                      # Reglas de negocio, ML.NET y BackgroundService de alertas
    ├── AdopcionAPI/                # REST API, Minimal APIs, JWT, ETag, IRouteConstraint, Scalar/OpenAPI
    ├── AdopcionWeb/                # ASP.NET Core MVC + InertiaCore + React 19 + HeroUI + Tailwind CSS v4
    └── Pruebas/                    # Proyecto xUnit (pruebas unitarias de Flujo + integración HTTP)
```

---

## 3. Stack Tecnológico

| Capa | Tecnologías |
| --- | --- |
| **Backend API** | .NET 10, ASP.NET Core Web API + Minimal APIs, OpenAPI + Scalar, JWT Bearer, RFC 9457 `ProblemDetails` |
| **Datos** | Entity Framework Core 10, SQL Server / Azure SQL / LocalDB, Fluent API, `RowVersion`, Stored Procedure |
| **Segundo Plano & ML** | `BackgroundService` + `PeriodicTimer` + `TimeProvider`, `Microsoft.ML` (ML.NET) |
| **Frontend Web** | ASP.NET Core MVC, `AspNetCore.InertiaCore`, `Vite.AspNetCore`, React 19, TypeScript, HeroUI, Tailwind CSS v4, Zustand |
| **Calidad & CI** | xUnit, Moq, `WebApplicationFactory<Program>`, EF Core InMemory, GitHub Actions |

---

## 4. Roles y Permisos

| Rol | Acceso y Responsabilidades |
| --- | --- |
| **Adoptante (público)** | Consultar catálogo disponible (`/`), ver detalle de mascota (`/Animales/{id}`) y enviar solicitudes (`/Adopcion/Solicitar/{animalId}`). |
| **Voluntario** | Consultar y registrar resultados/observaciones de visitas domiciliarias y seguimientos de 30, 60 y 90 días (`/voluntario`). |
| **Veterinario** | Consultar y registrar vacunas y consultas veterinarias (`/admin/historial-medico`) y revisar alertas (`/admin/alertas`). |
| **Coordinador** | Gestionar solicitudes, programar visitas, aprobar/rechazar, administrar inventario, consultar alertas y descargar los 4 reportes CSV. |
| **Administrador** | Acceso total a módulos administrativos y gestión de cuentas y roles de usuarios (`/admin/usuarios`). |

---

## 5. Reglas de Negocio Implementadas

- **RN-01:** Solo animales en estado `Disponible` reciben solicitudes; un animal `EnProceso` no admite otra solicitud activa (reforzado con índice único filtrado en BD).
- **RN-02:** Un animal solo puede recibir solicitudes (y ser aprobado) si tiene al día todas las vacunas obligatorias.
- **RN-03:** Un adoptante rechazado debe cumplir el período de espera configurado (`ReglasAdopcion:DiasEsperaTrasRechazo`) y no puede superar el máximo de animales en seguimiento simultáneos (`MaxAnimalesEnSeguimiento`).
- **RN-04:** Una solicitud solo puede pasar a `Aprobada` si cuenta con una visita domiciliaria con resultado `Favorable`.
- **RN-05:** Al aprobar una solicitud, se generan automáticamente y en la misma transacción los 3 seguimientos de **30, 60 y 90 días**, pasando el animal a `EnSeguimiento`.
- **RN-06:** `VencimientosSeguimientoWorker` (`BackgroundService`) detecta periódicamente seguimientos vencidos y vacunas próximas a vencer, genera alertas y las escala al coordinador.
- **RN-07:** Solo el seguimiento del hito de **90 días** cierra el ciclo: si es favorable el animal pasa a `Adoptado` (`AdopcionDefinitiva`); si falla regresa a `Disponible` (`AdopcionFallida`).
- **Concurrencia y Auditoría:** Cada cambio de estado usa `RowVersion` (concurrencia optimista → `409 Conflict`) y registra una entrada en `BitacoraSolicitudes`.

---

## 6. Requisitos Previos y Configuración de Secretos

- [.NET 10 SDK](https://dotnet.microsoft.com/)
- [Node.js 22+ / LTS](https://nodejs.org/) (para compilar el frontend React con Vite)
- SQL Server LocalDB o Azure SQL Database

### Configuración de User Secrets (sin credenciales en el repositorio)

Ejecute los siguientes comandos desde la raíz del repositorio antes de iniciar `AdopcionAPI`:

```powershell
dotnet user-secrets --project AdopcionAPI/AdopcionAPI/AdopcionAPI.csproj set "Jwt:Clave" "REEMPLAZAR_POR_CLAVE_ALEATORIA_DE_AL_MENOS_32_CARACTERES"
dotnet user-secrets --project AdopcionAPI/AdopcionAPI/AdopcionAPI.csproj set "Semilla:ClaveInicial" "Adopta2026!"
dotnet user-secrets --project AdopcionAPI/AdopcionAPI/AdopcionAPI.csproj set "ConnectionStrings:AdopcionDB" "Server=(localdb)\mssqllocaldb;Database=AdopcionMascotasDB;Trusted_Connection=True;TrustServerCertificate=True;"
```

En Azure / producción, configure las equivalentes como variables de entorno (`Jwt__Clave`, `Semilla__ClaveInicial`, `ConnectionStrings__AdopcionDB`, `Base__MigrarAlIniciar`, `Documentacion__Habilitar`).

---

## 7. Base de Datos, Migraciones y Semilla

El sistema utiliza dos contextos (`AdopcionContexto` para dominio y `UsuarioContexto` para seguridad). En desarrollo, con `Base:MigrarAlIniciar = true`, las migraciones y semillas se aplican automáticamente al arrancar `AdopcionAPI`.

Para aplicar migraciones o sembrar manualmente:

```powershell
# Aplicar migraciones manualmente
dotnet ef database update --project AdopcionAPI/DA --startup-project AdopcionAPI/AdopcionAPI --context AdopcionContexto
dotnet ef database update --project AdopcionAPI/DA --startup-project AdopcionAPI/AdopcionAPI --context UsuarioContexto

# Ejecutar semilla manual (--seed)
dotnet run --project AdopcionAPI/AdopcionAPI/AdopcionAPI.csproj -- --seed
```

Cuentas iniciales creadas por `SeguridadSeeder` (con la contraseña definida en `Semilla:ClaveInicial`):
- `admin@adopta.cr` (`Administrador`)
- `coordinador@adopta.cr` (`Coordinador`)
- `veterinario@adopta.cr` (`Veterinario`)
- `voluntario@adopta.cr` (`Voluntario`)

Consulte el modelo relacional completo en [docs/DIAGRAMA_ER.md](docs/DIAGRAMA_ER.md).

---

## 8. Ejecución Local

### Opción A: Visual Studio (Recomendado)
1. Abra `AdopcionAPI/AdopcionAPI.slnx`.
2. Seleccione el perfil de inicio **`API + Web`** (definido en `AdopcionAPI.slnLaunch`).
3. Presione **F5** para levantar `AdopcionAPI` (`http://localhost:5136`) y `AdopcionWeb` (`http://localhost:5091`) simultáneamente.

### Opción B: Línea de comandos
```powershell
# Terminal 1 — Backend API (http://localhost:5136, Scalar en /scalar/v1, estado en /estado.html)
dotnet run --project AdopcionAPI/AdopcionAPI/AdopcionAPI.csproj

# Terminal 2 — Frontend Web MVC + React/Vite (http://localhost:5091)
dotnet run --project AdopcionAPI/AdopcionWeb/AdopcionWeb.csproj
```

---

## 9. Pruebas Automatizadas, CI y Endpoints Destacados

### Ejecutar pruebas (xUnit)
```powershell
dotnet test AdopcionAPI/Pruebas/Pruebas.csproj --verbosity normal
```
El proyecto `AdopcionAPI/Pruebas/` incluye:
- **42 pruebas unitarias** sobre la capa `Flujo` (reglas RN-01 a RN-07, máquinas de estados, visitas, seguimientos, alertas de vacunas, catálogo, usuarios/autenticación y ML.NET) usando `Moq` y un `TimeProvider` determinista (`RelojFijo`).
- **8 pruebas de integración HTTP** usando `WebApplicationFactory<Program>` y EF Core InMemory (salud, catálogo público, `ETag`/`304`, restricción `IRouteConstraint` `{cedula:cedulaCR}`, autenticación JWT `401`, autorización por rol `403`/`200` y flujo completo de creación de solicitud con bitácora).

El flujo de GitHub Actions ([.github/workflows/ci.yml](.github/workflows/ci.yml)) restaura, compila y ejecuta `dotnet test` automáticamente en cada `push` y `pull_request` hacia `main`.

### Endpoints y Características Avanzadas
- **OpenAPI + Scalar:** `/openapi/v1.json` y `/scalar/v1`
- **Página de estado estática:** `/estado.html` y `/salud`
- **Minimal APIs + `IRouteConstraint`:** `GET /api/minimal/tablero-resumen` (procedimiento almacenado) y `GET /api/minimal/validar-cedula/{cedula:cedulaCR}`
- **Caching HTTP (`ETag`/`304`):** `GET /api/razas` y `GET /api/razas/{id}`
- **Consulta TSE:** `GET /api/tse/{cedula}`
- **Machine Learning (ML.NET):** `POST /api/ml/entrenar`, `GET /api/ml/modelo`, `GET /api/ml/predecir/{solicitudId}`
- **Reportes CSV (UTF-8 BOM):** `/admin/reportes/csv/adopciones`, `/admin/reportes/csv/seguimientos-vencidos`, `/admin/reportes/csv/vacunas-proximas`, `/admin/reportes/csv/permanencia-refugio`

---

## 10. Documentación Complementaria y Equipo

- **Decisiones Arquitectónicas:** [DECISIONES.md](DECISIONES.md)
- **Diagrama Entidad-Relación:** [docs/DIAGRAMA_ER.md](docs/DIAGRAMA_ER.md)
- **Empaquetado limpio de entrega:** `.\scripts\empaquetar-entrega.ps1`

### Integrantes (Grupo 1)
- **Héctor Samuel Méndez Guerrero** — Base de datos, migraciones, validaciones, reglas de negocio, API avanzado y Azure SQL
- **Steven Uziel García Sobalvarro** — Seguridad JWT/Roles, integración TSE, Antiforgery, desacople `AdopcionWeb` y limpieza API
- **Santiago Barquero Torres** — Modelo predictivo ML.NET, capa de datos y soporte backend
- **Ángel Yader Paniagua Mora** — Frontend React + HeroUI + Inertia.js, portal público/voluntario/admin, reportes CSV, pruebas xUnit y documentación
