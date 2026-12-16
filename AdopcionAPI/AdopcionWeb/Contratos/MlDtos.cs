using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace Abstracciones.ML
{
    public class MlDtos
    {

        public class EntrenarDTO
        {
            public OrigenDatos Origen { get; set; } = OrigenDatos.Sintetico;
            [Range(200, 50000)] public int FilasSinteticas { get; set; } = 1000;
            [Range(0.05, 0.5)] public double TasaDevolucion { get; set; } = 0.20;
            public int? Semilla { get; set; }
        }

        public record PrediccionDto(int? SolicitudId, int AnimalId, int AdoptanteId, double ProbabilidadExito,
           double Puntaje, NivelPrediccion Nivel, string ModeloVersion, string ModeloOrigen, string? Advertencia);


    }
}
