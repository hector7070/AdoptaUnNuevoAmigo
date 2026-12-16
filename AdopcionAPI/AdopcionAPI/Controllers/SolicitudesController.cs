using Abstracciones.Solicitudes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using static Abstracciones.Solicitudes.SolicitudAdopcionDtos;

namespace AdopcionAPI.Controllers
{

    [Route("api/[controller]")]
    [ApiController]
    public class SolicitudesController : ControllerBase
    {

        private readonly ISolicitudFlujo _flujo;
        public SolicitudesController(ISolicitudFlujo flujo) => _flujo = flujo;

        private string? ObtenerCorreoUsuario() =>
            User.FindFirstValue(ClaimTypes.Email) ?? User.Identity?.Name;

        [Authorize(Roles = "Administrador,Coordinador,Voluntario")]
        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<SolicitudDto>>> Listar([FromQuery] SolicitudFiltro filtro, CancellationToken ct)
        {
            var r = await _flujo.ListarAsync(filtro, ct);
            Response.Headers["X-Total-Count"] = r.Total.ToString();
            Response.Headers["X-Page"] = r.Pagina.ToString();
            Response.Headers["X-Page-Size"] = r.Tamano.ToString();
            return Ok(r.Items);
        }

        [Authorize(Roles = "Administrador,Coordinador,Voluntario")]
        [HttpGet("{id:int:min(1)}")]
        public async Task<ActionResult<SolicitudDto>> Obtener(int id, CancellationToken ct) =>
            Ok(await _flujo.ObtenerAsync(id, ct));

        [Authorize(Roles = "Administrador,Coordinador,Voluntario")]
        [HttpGet("{id:int:min(1)}/bitacora")]
        [ProducesResponseType<IReadOnlyList<BitacoraSolicitudDto>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<IReadOnlyList<BitacoraSolicitudDto>>> ObtenerBitacora(int id, CancellationToken ct) =>
            Ok(await _flujo.ListarBitacoraAsync(id, ct));

        [AllowAnonymous]
        [HttpPost]
        [ProducesResponseType<SolicitudDto>(StatusCodes.Status201Created)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<SolicitudDto>> Crear(SolicitudCrearDTO dto, CancellationToken ct)
        {
            var creada = await _flujo.CrearAsync(dto, ct, ObtenerCorreoUsuario());
            return CreatedAtAction(nameof(Obtener), new { id = creada.IdSolicitud }, creada);
        }

        [Authorize(Roles = "Administrador,Coordinador")]
        [HttpPatch("{id:int:min(1)}/estado")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CambiarEstado(int id, SolicitudCambiarEstadoDTO dto, CancellationToken ct)
        {
            await _flujo.CambiarEstadoAsync(id, dto.Estado, ct, ObtenerCorreoUsuario(), dto.Comentario, dto.RowVersion);
            return NoContent();
        }


    }
}
