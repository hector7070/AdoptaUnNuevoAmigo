using Abstracciones.Reportes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AdopcionAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
    [Authorize(Roles = "Administrador,Coordinador")]
public class ReportesController : ControllerBase
{
    private readonly IReporteFlujo _reporteFlujo;

    public ReportesController(IReporteFlujo reporteFlujo) => _reporteFlujo = reporteFlujo;

    [HttpGet("resumen-sp")]
    [ProducesResponseType<ResumenTableroDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ResumenTableroDto>> ObtenerResumenTablero(CancellationToken ct) =>
        Ok(await _reporteFlujo.ObtenerResumenTableroAsync(ct));
}
