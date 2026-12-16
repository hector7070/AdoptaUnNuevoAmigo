# Diagrama Entidad-Relación (ER) — Adopta Un Nuevo Amigo

Modelo relacional actualizado correspondiente a los contextos **`AdopcionContexto`** (dominio operativo del refugio) y **`UsuarioContexto`** (seguridad y roles) en Entity Framework Core 10.

```mermaid
erDiagram
    Especies ||--o{ Razas : "tiene"
    Razas ||--o{ Animales : "clasifica"
    TiposViviendas ||--o{ Adoptantes : "describe"

    Animales ||--o{ Vacunaciones : "recibe"
    TiposVacunas ||--o{ Vacunaciones : "define"

    Animales ||--o{ ConsultasVeterinarias : "atiende"
    Veterinarias ||--o{ ConsultasVeterinarias : "registra"

    Animales ||--o{ SolicitudesAdopcion : "es_solicitado_en"
    Adoptantes ||--o{ SolicitudesAdopcion : "envia"

    SolicitudesAdopcion ||--o{ BitacoraSolicitudes : "audita"
    SolicitudesAdopcion ||--o{ VisitasDomiciliarias : "evalua"
    Voluntarios ||--o{ VisitasDomiciliarias : "realiza"

    SolicitudesAdopcion ||--o{ SeguimientosPostAdopcion : "genera_30_60_90"
    SeguimientosPostAdopcion ||--o{ AlertasSeguimiento : "dispara"

    SolicitudesAdopcion ||--o{ EventosAdopcion : "registra_cierre"
    Animales ||--o{ EventosAdopcion : "historial_evento"

    Especies {
        int IdEspecie PK
        string Nombre UK
        string Descripcion
        bool Activo
        datetime FechaRegistro
    }

    Razas {
        int IdRaza PK
        int EspecieId FK
        string Nombre
        string Descripcion
        datetime FechaRegistro
    }

    TiposViviendas {
        int IdTipoVivienda PK
        string Nombre UK
        string Descripcion
        bool Activo
        datetime FechaRegistro
    }

    Animales {
        int IdAnimal PK
        int RazaId FK
        string Nombre
        datetime FechaNacimiento
        string Sexo
        string Tamanio
        string Esterilizado
        string Estado "Disponible|EnProceso|EnSeguimiento|Adoptado|NoAdoptable"
        bool Activo
        string FotoUrl "nullable"
        string Descripcion "nullable"
    }

    Adoptantes {
        int IdAdoptante PK
        int TipoViviendaId FK
        string Identificacion "9-20 chars sin guiones"
        string Nombre
        string Contacto
        string OtrasMascotas
        bool HayNinosEnCasa
        bool ExperienciaPreviaMascotas
        int HorasFueraDeCasa
        int CantidadOtrasMascotas
        datetime FechaRegistro
        bool Activo
    }

    TiposVacunas {
        int IdTipoVacuna PK
        string Nombre UK
        bool Obligatoria
        bool Activo
    }

    Vacunaciones {
        int IdVacunacion PK
        int AnimalId FK
        int TipoVacunaId FK
        datetime Fecha
        datetime ProximaDosis
    }

    Veterinarias {
        int Id PK
        string Nombre
        datetime FechaRegistro
        string Diagnostico
        string Tratamiento
        bool Activo
    }

    ConsultasVeterinarias {
        int IdConsulta PK
        int VeterinariaId FK
        int AnimalId FK
        datetime Fecha
        string Diagnostico
        string Tratamiento
    }

    SolicitudesAdopcion {
        int IdSolicitud PK
        int AnimalId FK
        int AdoptanteId FK
        datetime FechaSolicitud
        datetime FechaResolucion "nullable"
        string Estado "Enviada|EnRevision|VisitaProgramada|Aprobada|Rechazada|Cancelada"
        rowversion RowVersion "Concurrencia optimista"
    }

    BitacoraSolicitudes {
        int Id PK
        int SolicitudId FK
        string EstadoAnterior "nullable"
        string EstadoNuevo
        string UsuarioCorreo
        string Comentario
        datetime FechaUtc
    }

    Voluntarios {
        int IdVoluntario PK
        string Nombre
        string Contacto
        bool Activo
    }

    VisitasDomiciliarias {
        int IdVisita PK
        int SolicitudId FK
        int VoluntarioId FK
        datetime Fecha
        string Resultado "Pendiente|Favorable|Desfavorable"
        string Observaciones "nullable"
    }

    SeguimientosPostAdopcion {
        int IdSeguimiento PK
        int SolicitudId FK
        int Hito "30|60|90"
        datetime FechaProgramada
        datetime FechaRealizada "nullable"
        string Estado "Pendiente|Favorable|Desfavorable|Vencido|Omitido"
        string Observaciones "nullable"
    }

    AlertasSeguimiento {
        int IdAlerta PK
        int SeguimientoId FK
        datetime FechaCreacion
        string Mensaje
        bool EscaladaAlCoordinador
        datetime FechaEscalada "nullable"
    }

    EventosAdopcion {
        int IdEvento PK
        int SolicitudId FK
        int AnimalId FK
        string Tipo "AdopcionDefinitiva|AdopcionFallida"
        datetime Fecha
        string Detalle
    }

    Usuarios {
        int IdUsuario PK
        string Nombre
        string ApellidoPaterno
        string ApellidoMaterno "nullable"
        string Correo UK
        string NombreUsuario
        string ContraseniaHash
        string Rol "Administrador|Coordinador|Veterinario|Voluntario"
        bool Activo
    }
```

## Restricciones e Índices Clave en Base de Datos

| Tabla | Regla / Índice | Propósito |
| --- | --- | --- |
| `SolicitudesAdopcion` | Índice único filtrado sobre `AnimalId` donde `Estado` es activo (`Enviada`, `EnRevision`, `VisitaProgramada`) | Garantiza **RN-01** a nivel de motor SQL (máximo una solicitud activa por animal). |
| `SolicitudesAdopcion` | Columna `RowVersion` (`timestamp`/`rowversion`) | Habilita concurrencia optimista (`409 Conflict`) al cambiar estados. |
| `VisitasDomiciliarias` | Índice único filtrado sobre `SolicitudId` donde `Resultado = Pendiente` | Evita programar múltiples visitas pendientes simultáneas para la misma solicitud. |
| `SeguimientosPostAdopcion` | Índice único compuesto `(SolicitudId, Hito)` | Asegura exactamente un hito de 30, uno de 60 y uno de 90 días por solicitud aprobada. |
| `ConsultasVeterinarias` | Entidad asociativa N:M entre `Animales` y `Veterinarias` | Modela la relación muchos-a-muchos con atributos propios (`Fecha`, `Diagnostico`, `Tratamiento`). |
| `Usuarios` | Índice único sobre `Correo` | Garantiza unicidad de cuentas en `UsuarioContexto`. |
| `sp_ResumenTableroAdopcion` | Procedimiento almacenado en migración `20261216025543_ConcurrenciaBitacoraYResumenSp` | Calcula métricas agregadas del tablero invocadas desde EF Core (`ReporteDA`). |
