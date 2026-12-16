# Decisiones Arquitectónicas (ADR) — Adopta Un Nuevo Amigo

Este documento registra las principales decisiones técnicas tomadas durante el desarrollo del sistema, su contexto, las alternativas evaluadas y sus consecuencias.

---

## ADR-01: Arquitectura en Capas con Desacoplamiento Total entre `AdopcionAPI` y `AdopcionWeb`

- **Contexto:** La aplicación cuenta con un API REST (`AdopcionAPI`) y un sitio web MVC (`AdopcionWeb`). Inicialmente `AdopcionWeb` referenciaba el proyecto `Abstracciones` para reutilizar DTOs.
- **Decisión:** Mantener una separación estricta en 4 capas en el backend (`Abstracciones`, `DA`, `Flujo`, `AdopcionAPI`) y **desacoplar completamente `AdopcionWeb`** eliminando su `ProjectReference` a `Abstracciones`, creando contratos propios en `AdopcionWeb/Contratos/` y una solución independiente `AdopcionWeb.slnx`.
- **Alternativas consideradas:** Compartir un paquete NuGet interno o mantener la referencia directa entre proyectos.
- **Consecuencias:** `AdopcionWeb` puede compilarse y desplegarse de forma autónoma consumiendo únicamente contratos HTTP JSON; el costo es mantener sincronizados los contratos DTO en `AdopcionWeb/Contratos/` cuando cambia la API.

---

## ADR-02: Frontend React + HeroUI Integrado sobre ASP.NET Core MVC con Inertia.js

- **Contexto:** Se requería una interfaz moderna y responsiva para 4 roles con tablas filtrables, pestañas, modales y formularios interactivos, sin abandonar ASP.NET Core MVC ni construir una SPA desacoplada que duplicara rutas y cookies de sesión.
- **Decisión:** Integrar **React 19 + TypeScript + HeroUI + Tailwind CSS v4** dentro de `AdopcionWeb` mediante `AspNetCore.InertiaCore` y `Vite.AspNetCore`. Los controladores MVC siguen siendo dueños del enrutamiento, la autorización por cookie y el consumo de `AdopcionAPI`, pasando los datos como props tipadas a las páginas React.
- **Alternativas consideradas:** Razor Views tradicionales con jQuery/Bootstrap, o una SPA completamente separada llamando directo a `AdopcionAPI` desde el navegador.
- **Consecuencias:** Experiencia de usuario fluida tipo SPA sin exponer el token JWT al navegador ni gestionar CORS complejo. La generación de tipos TypeScript desde OpenAPI (`openapi-typescript`) mantiene contratos consistentes entre API y React.

---

## ADR-03: Autenticación Híbrida BFF (Cookie en Web + JWT Bearer en API) con Interruptor `Seguridad:Exigir`

- **Contexto:** `AdopcionAPI` debe ser stateless y protegido por roles vía JWT, mientras que `AdopcionWeb` sirve vistas de navegador que requieren protección contra CSRF (`[ValidateAntiForgeryToken]`).
- **Decisión:** Al iniciar sesión en `AdopcionWeb`, el controlador obtiene un JWT desde `POST /api/auth/login` y lo guarda dentro de una cookie `HttpOnly` cifrada. Un `DelegatingHandler` (`TokenApiHandler`) adjunta automáticamente `Authorization: Bearer <token>` a las llamadas salientes de `IHttpClientFactory`. En `AdopcionAPI`, el interruptor `Seguridad:Exigir = true` activa una `FallbackPolicy` que exige autenticación por defecto, dejando `[AllowAnonymous]` únicamente en el catálogo público, `/salud`, `/api/auth/login` y `/api/tse/{cedula}`.
- **Alternativas consideradas:** Almacenar el JWT en `localStorage` del navegador.
- **Consecuencias:** Mitiga robo de tokens vía XSS (la cookie es `HttpOnly`) y combina defensa CSRF mediante `X-CSRF-TOKEN` sincronizado en `axios` + `[ValidateAntiForgeryToken]` en todos los POST de `AdopcionWeb`.

---

## ADR-04: Transacciones Atómicas, Concurrencia Optimista (`RowVersion`) y Bitácora de Auditoría

- **Contexto:** El flujo de adopción sincroniza dos máquinas de estados (`SolicitudAdopcion` y `Animal`) y genera seguimientos de 30, 60 y 90 días al aprobar. Dos coordinadores podrían intentar resolver la misma solicitud simultáneamente.
- **Decisión:** Ejecutar todas las actualizaciones relacionadas (estado de solicitud, estado de animal, creación de 3 seguimientos e inserción en `BitacoraSolicitudes`) dentro de un único `SaveChangesAsync` transaccional. Además, agregar una columna `RowVersion` (`IsRowVersion()`) en `SolicitudAdopcion` para detectar ediciones concurrentes y devolver `409 Conflict` (`ConflictoConcurrenciaException` vía `ManejadorExcepcionesGlobal`).
- **Alternativas consideradas:** Bloqueos pesimistas en base de datos o llamadas separadas por cada entidad.
- **Consecuencias:** Garantiza consistencia fuerte sin estados intermedios corruptos, evita bloqueos prolongados en Azure SQL y deja historial cronológico consultable en el modal de bitácora del coordinador.

---

## ADR-05: Serialización de Enums como Texto en `Abstracciones`

- **Contexto:** `AdopcionAPI` serializaba enums como texto mediante `JsonStringEnumConverter`, pero `InertiaCore` serializaba los DTOs de `AdopcionWeb` hacia React como enteros, obligando a duplicar mapas numéricos en TypeScript.
- **Decisión:** Aplicar `[JsonConverter(typeof(JsonStringEnumConverter))]` directamente sobre los enums de dominio en `Abstracciones` y registrar el convertidor en `AdopcionWeb/Program.cs`, mientras EF Core continúa almacenando los valores en SQL Server sin alterar el esquema.
- **Alternativas consideradas:** Mantener funciones de conversión numérico-a-texto en cada componente React.
- **Consecuencias:** Unifica los contratos JSON entre API, OpenAPI (`api.generated.ts`), Inertia y React, eliminando código de mapeo redundante y mejorando la legibilidad de los payloads.

---

## ADR-06: Tareas en Segundo Plano Desacopladas del Temporizador (`BackgroundService` + `TimeProvider`)

- **Contexto:** RN-06 exige detectar automáticamente seguimientos vencidos y vacunas próximas a vencer para generar alertas y escalarlas al coordinador.
- **Decisión:** Separar el bucle temporizado (`VencimientosSeguimientoWorker` con `PeriodicTimer` y scopes explícitos vía `IServiceScopeFactory`) de la lógica ejecutable (`VencimientosSeguimientoFlujo` y `AlertasVacunasFlujo`), inyectando `TimeProvider` en toda la capa `Flujo`.
- **Alternativas consideradas:** Usar `DateTime.UtcNow` directamente dentro del `BackgroundService` o depender de un scheduler externo (Hangfire/Quartz).
- **Consecuencias:** Cero dependencias de infraestructura externa y pruebas unitarias 100% deterministas mediante un `RelojFijo : TimeProvider` sin esperas reales ni timers frágiles.

---

## ADR-07: Modelo Predictivo con ML.NET Entrenable con Datos Reales o Sintéticos

- **Contexto:** Un refugio recién desplegado no dispone desde el día uno de cientos de adopciones cerradas a 90 días para entrenar un modelo supervisado.
- **Decisión:** Implementar `ModeloAdopcionMlNet` (`Microsoft.ML`) con soporte para entrenamiento sobre datos históricos reales (`OrigenDatos.Real`) o sobre un generador sintético reproducible (`GeneradorDatasetSintetico` con semilla fija), validando umbrales mínimos por clase (`MlOpciones`) y etiquetando siempre las predicciones sintéticas con una advertencia visible en `SolicitudesPage`.
- **Alternativas consideradas:** Usar un puntaje heurístico fijo o exigir un microservicio externo en Python.
- **Consecuencias:** El modelo corre embebido en el proceso .NET sin infraestructura adicional, permite demostrar el flujo ML completo desde el primer despliegue y transiciona de forma transparente a datos reales conforme el refugio cierra ciclos de 90 días.

---

## ADR-08: Pruebas de Integración con `WebApplicationFactory<Program>` + EF Core InMemory para CI Portable

- **Contexto:** El pipeline de GitHub Actions corre en `ubuntu-latest`, donde no está disponible SQL Server LocalDB ni se deben exponer credenciales de Azure SQL en pruebas de Pull Requests.
- **Decisión:** Crear `AdopcionApiFactory` heredando de `WebApplicationFactory<Program>` en entorno `Testing`, reemplazando los registros `SqlServer` de `AdopcionContexto` y `UsuarioContexto` por bases `InMemory` aisladas por fixture, desactivando el `BackgroundService` y sembrando datos deterministas para probar el pipeline HTTP real (rutas, JWT, roles, ETag, restricciones de ruta y persistencia).
- **Alternativas consideradas:** Levantar un contenedor SQL Server en cada ejecución de CI o depender de una BD compartida en Azure.
- **Consecuencias:** La suite completa (unitarias + integración) se ejecuta en pocos segundos tanto en Windows como en Linux CI, con aislamiento total y cero dependencias externas.
