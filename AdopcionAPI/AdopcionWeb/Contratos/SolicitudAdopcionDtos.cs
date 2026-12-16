using Abstracciones.Comunes;
using System;
using System.ComponentModel.DataAnnotations;

namespace Abstracciones.Solicitudes
{
    public class SolicitudAdopcionDtos
    {
        public class SolicitudCrearDTO
        {
            [Range(1, int.MaxValue, ErrorMessage = "El animal es obligatorio.")]
            public int AnimalId { get; set; }

            [Range(1, int.MaxValue, ErrorMessage = "El adoptante es obligatorio.")]
            public int AdoptanteId { get; set; }
        }

        public class SolicitudCambiarEstadoDTO
        {
            [Required(ErrorMessage = "El estado es obligatorio.")]
            [EnumDataType(typeof(EstadoSolicitud), ErrorMessage = "El estado no es válido.")]
            public EstadoSolicitud Estado { get; set; }

            [StringLength(500, ErrorMessage = "El comentario no puede superar los 500 caracteres.")]
            public string? Comentario { get; set; }

            /// <summary>Token opcional de concurrencia optimista (RowVersion en Base64).</summary>
            public byte[]? RowVersion { get; set; }
        }

        public record SolicitudDto(
            int IdSolicitud,
            int AnimalId,
            string? AnimalNombre,
            int AdoptanteId,
            string? AdoptanteNombre,
            DateTime FechaSolicitud,
            DateTime? FechaResolucion,
            EstadoSolicitud Estado,
            byte[]? RowVersion = null);

        public record BitacoraSolicitudDto(
            int Id,
            int SolicitudId,
            EstadoSolicitud? EstadoAnterior,
            EstadoSolicitud EstadoNuevo,
            string UsuarioCorreo,
            string? Comentario,
            DateTime FechaUtc);

        public class SolicitudFiltro : ParametrosPaginacion
        {
            public int? AnimalId { get; set; }
            public int? AdoptanteId { get; set; }
            public EstadoSolicitud? Estado { get; set; }
            public string Orden { get; set; } = "-fecha";
        }
    }
}
