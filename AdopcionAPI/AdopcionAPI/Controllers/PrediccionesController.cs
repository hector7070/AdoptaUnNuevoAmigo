using Abstracciones.ML;
using Abstracciones.Usuarios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using static Abstracciones.ML.MlDtos;

namespace AdopcionAPI.Controllers
{

    [ApiController]
    [Authorize]
    public class PrediccionesController: ControllerBase
    {

        private readonly IPrediccionFlujo _flujo;
        public PrediccionesController(IPrediccionFlujo flujo) => _flujo = flujo;

        [HttpGet("api/solicitudes/{id:int:min(1)}/prediccion")]
        public async Task<ActionResult<PrediccionDto>> PorSolicitud(int id, CancellationToken ct) =>
            Ok(await _flujo.PredecirSolicitudAsync(id, ct));

        // Para evaluar un par ANTES de crear la solicitud (el caso de uso real).
        [HttpGet("api/ml/prediccion")]
        public async Task<ActionResult<PrediccionDto>> PorPar([FromQuery, Range(1, int.MaxValue)] int animalId,
            [FromQuery, Range(1, int.MaxValue)] int adoptanteId, CancellationToken ct) =>
            Ok(await _flujo.PredecirParAsync(animalId, adoptanteId, ct));

        [HttpGet("api/ml/modelo")]
        public ActionResult<ModeloInfo> Modelo() => Ok(_flujo.ObtenerModeloInfo());

        [HttpPost("api/ml/entrenar")]
        [Authorize(Roles = nameof(RolUsuario.Administrador))]   
        public async Task<ActionResult<ModeloInfo>> Entrenar(EntrenarDTO dto, CancellationToken ct) =>
            Ok(await _flujo.EntrenarAsync(dto, ct));

    }
}
