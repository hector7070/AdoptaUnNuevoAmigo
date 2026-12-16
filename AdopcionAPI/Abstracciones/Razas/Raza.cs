using Abstracciones.Especies;
using System;
using System.Collections.Generic;
using System.Text;

namespace Abstracciones.Razas
{
    public class Raza
    {

        public int IdRaza { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public DateTime FechaRegistro { get; set; }
        public int EspecieId { get; set; }
        public Especie Especie { get; set; } = null!;

        public List<Abstracciones.Animales.Animal> Animales { get; set; } = null!;

    }
}
