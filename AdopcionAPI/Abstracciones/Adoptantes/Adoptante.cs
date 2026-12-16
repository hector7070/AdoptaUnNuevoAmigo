using Abstracciones.TiposViviendas;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json.Serialization;

namespace Abstracciones.Adoptantes
{

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum EstadoAdoptante { Activo, EnEspera }

    public class Adoptante
    {

        public int IdAdoptante { get; set; }
        public string Identificacion { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public string Contacto { get; set; } = string.Empty;
        public string OtrasMascotas { get; set; } = string.Empty;
        public int TipoViviendaId { get; set; }

        public TipoVivienda TipoVivienda { get; set; } = null!;

        public DateTime FechaRegistro { get; set; }
       
        public bool Activo { get; set; }

        public bool ExperienciaPreviaMascotas { get; set; } 
        public bool HayNinosEnCasa { get; set; }
        public int HorasFueraDeCasa { get; set; }
        public int CantidadOtrasMascotas { get; set; }


    }
}
