using System;
using System.Collections.Generic;
using System.Text;

namespace Abstracciones.Veterinarias
{
    public  class Veterinaria
    {

        public int IdVeterinaria { get; set; }
        public DateTime FechaRegistro { get; set; } 

        public string Nombre { get; set; } = string.Empty;
        public string Diagnostico { get; set; } = string.Empty;
        public string Tratamiento { get; set; } = string.Empty;
        public bool Activo { get; set; }


    }
}
