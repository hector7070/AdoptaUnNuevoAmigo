using Abstracciones.Tse;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AdopcionAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [AllowAnonymous]
    public class TseController : ControllerBase
    {
        private readonly ITseCliente _tse;

        public TseController(ITseCliente tse) => _tse = tse;

        [HttpGet("{cedula:cedulaCR}")]
        [ProducesResponseType<TsePersonaDto>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
        public async Task<ActionResult<TsePersonaDto>> Consultar(string cedula, CancellationToken ct)
        {
            try
            {
                var persona = await _tse.ObtenerPorCedulaAsync(cedula, ct);
                if (persona is null)
                    return NotFound(new ProblemDetails { Title = "No se encontró la persona en el TSE." });

                return Ok(persona);
            }
            catch (HttpRequestException)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    new ProblemDetails { Title = "No se pudo consultar el TSE." });
            }
            catch (System.Text.Json.JsonException)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    new ProblemDetails { Title = "No se pudo consultar el TSE." });
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    new ProblemDetails { Title = "No se pudo consultar el TSE." });
            }
        }
    }
}
