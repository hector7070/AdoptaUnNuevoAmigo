using System.Text.Json.Serialization;

namespace Abstracciones.Adoptantes
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum EstadoAdoptante { Activo, EnEspera }
}

namespace Abstracciones.Animales
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum EstadoAnimal { Disponible, EnProceso, EnSeguimiento, Adoptado, NoAdoptable }
}

namespace Abstracciones.Seguimientos
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum HitoSeguimiento { Dias30 = 30, Dias60 = 60, Dias90 = 90 }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum EstadoSeguimiento { Pendiente, Favorable, Desfavorable, Vencido, Omitido }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum TipoEventoAdopcion { AdopcionDefinitiva, AdopcionFallida }
}

namespace Abstracciones.Solicitudes
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum EstadoSolicitud { Enviada, EnRevision, VisitaProgramada, Aprobada, Rechazada, Cancelada }
}

namespace Abstracciones.VisitasDomiciliarias
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum ResultadoVisita { Pendiente, Favorable, Desfavorable }
}
