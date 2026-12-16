using Abstracciones.Excepciones;
using Abstracciones.Solicitudes;
using Abstracciones.VisitasDomiciliarias;
using Flujo.VisitasDomiciliarias;
using Moq;
using Pruebas.Helpers;
using static Abstracciones.VisitasDomiciliarias.VisitaDtos;

namespace Pruebas.Unitarias;

public class VisitaFlujoTests
{
    private static readonly DateTime Ahora = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

    private readonly Mock<IVisitaDA> _visitaDA = new();
    private readonly Mock<ISolicitudDA> _solicitudDA = new();
    private readonly Mock<IVoluntarioDA> _voluntarioDA = new();
    private readonly RelojFijo _reloj = new(Ahora);

    private VisitaFlujo CrearSut() => new(_visitaDA.Object, _solicitudDA.Object, _voluntarioDA.Object, _reloj);

    [Fact]
    public async Task CrearAsync_CuandoSolicitudEstaEnviada_LanzaConflictoException()
    {
        _solicitudDA.Setup(x => x.ObtenerPorIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(new SolicitudAdopcion
        {
            IdSolicitud = 1,
            Estado = EstadoSolicitud.Enviada
        });

        var sut = CrearSut();

        await Assert.ThrowsAsync<ConflictoException>(() =>
            sut.CrearAsync(new VisitaCrearDTO { SolicitudId = 1, VoluntarioId = 2, Fecha = Ahora.AddDays(1) }, CancellationToken.None));
    }

    [Fact]
    public async Task CrearAsync_CuandoVoluntarioNoExisteOInactivo_LanzaValidacionNegocioException()
    {
        _solicitudDA.Setup(x => x.ObtenerPorIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(new SolicitudAdopcion
        {
            IdSolicitud = 1,
            Estado = EstadoSolicitud.EnRevision
        });
        _voluntarioDA.Setup(x => x.ExisteActivoAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var sut = CrearSut();

        await Assert.ThrowsAsync<ValidacionNegocioException>(() =>
            sut.CrearAsync(new VisitaCrearDTO { SolicitudId = 1, VoluntarioId = 2, Fecha = Ahora.AddDays(1) }, CancellationToken.None));
    }

    [Fact]
    public async Task CrearAsync_CuandoFechaEsAnteriorAHoy_LanzaValidacionNegocioException()
    {
        _solicitudDA.Setup(x => x.ObtenerPorIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(new SolicitudAdopcion
        {
            IdSolicitud = 1,
            Estado = EstadoSolicitud.EnRevision
        });
        _voluntarioDA.Setup(x => x.ExisteActivoAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var sut = CrearSut();

        await Assert.ThrowsAsync<ValidacionNegocioException>(() =>
            sut.CrearAsync(new VisitaCrearDTO { SolicitudId = 1, VoluntarioId = 2, Fecha = Ahora.AddDays(-1) }, CancellationToken.None));
    }

    [Fact]
    public async Task CrearAsync_CuandoFechaEsHoy_PermiteProgramarVisitaMismoDia()
    {
        _solicitudDA.Setup(x => x.ObtenerPorIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(new SolicitudAdopcion
        {
            IdSolicitud = 1,
            Estado = EstadoSolicitud.EnRevision
        });
        _voluntarioDA.Setup(x => x.ExisteActivoAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _visitaDA.Setup(x => x.ExistePendienteAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _visitaDA.Setup(x => x.AgregarAsync(It.IsAny<VisitaDomiciliaria>(), It.IsAny<CancellationToken>()))
            .Callback<VisitaDomiciliaria, CancellationToken>((v, _) => v.IdVisita = 20)
            .ReturnsAsync((VisitaDomiciliaria v, CancellationToken _) => v);
        _visitaDA.Setup(x => x.ObtenerPorIdAsync(20, It.IsAny<CancellationToken>())).ReturnsAsync(new VisitaDomiciliaria
        {
            IdVisita = 20,
            SolicitudId = 1,
            VoluntarioId = 2,
            Fecha = Ahora,
            Resultado = ResultadoVisita.Pendiente,
            Voluntario = new Voluntario { IdVoluntario = 2, Nombre = "Juan" }
        });

        var sut = CrearSut();
        var dto = await sut.CrearAsync(new VisitaCrearDTO { SolicitudId = 1, VoluntarioId = 2, Fecha = Ahora }, CancellationToken.None);

        Assert.Equal(20, dto.IdVisita);
        Assert.Equal(ResultadoVisita.Pendiente, dto.Resultado);
    }

    [Fact]
    public async Task RegistrarResultadoAsync_CuandoVisitaEsHoyMasTarde_PermiteRegistrarResultadoInmediato()
    {
        _visitaDA.Setup(x => x.ObtenerPorIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(new VisitaDomiciliaria
        {
            IdVisita = 7,
            Fecha = Ahora.AddHours(2),
            Resultado = ResultadoVisita.Pendiente
        });
        _visitaDA.Setup(x => x.RegistrarResultadoAsync(7, ResultadoVisita.Favorable, "Todo en orden", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var sut = CrearSut();
        await sut.RegistrarResultadoAsync(7, new VisitaResultadoDTO { Resultado = ResultadoVisita.Favorable, Observaciones = "Todo en orden" }, CancellationToken.None);

        _visitaDA.Verify(x => x.RegistrarResultadoAsync(7, ResultadoVisita.Favorable, "Todo en orden", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RegistrarResultadoAsync_CuandoVisitaEsDiaFuturo_LanzaValidacionNegocioException()
    {
        _visitaDA.Setup(x => x.ObtenerPorIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(new VisitaDomiciliaria
        {
            IdVisita = 7,
            Fecha = Ahora.AddDays(2),
            Resultado = ResultadoVisita.Pendiente
        });

        var sut = CrearSut();

        await Assert.ThrowsAsync<ValidacionNegocioException>(() =>
            sut.RegistrarResultadoAsync(7, new VisitaResultadoDTO { Resultado = ResultadoVisita.Favorable, Observaciones = "Adelantado" }, CancellationToken.None));
    }

    [Fact]
    public async Task CrearAsync_CuandoSolicitudYaTieneVisitaPendiente_LanzaConflictoException()
    {
        _solicitudDA.Setup(x => x.ObtenerPorIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(new SolicitudAdopcion
        {
            IdSolicitud = 1,
            Estado = EstadoSolicitud.VisitaProgramada
        });
        _voluntarioDA.Setup(x => x.ExisteActivoAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _visitaDA.Setup(x => x.ExistePendienteAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var sut = CrearSut();

        await Assert.ThrowsAsync<ConflictoException>(() =>
            sut.CrearAsync(new VisitaCrearDTO { SolicitudId = 1, VoluntarioId = 2, Fecha = Ahora.AddDays(2) }, CancellationToken.None));
    }

    [Fact]
    public async Task RegistrarResultadoAsync_CuandoDesfavorableSinObservaciones_LanzaValidacionNegocioException()
    {
        _visitaDA.Setup(x => x.ObtenerPorIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(new VisitaDomiciliaria
        {
            IdVisita = 7,
            Fecha = Ahora.AddHours(-1),
            Resultado = ResultadoVisita.Pendiente
        });

        var sut = CrearSut();

        await Assert.ThrowsAsync<ValidacionNegocioException>(() =>
            sut.RegistrarResultadoAsync(7, new VisitaResultadoDTO { Resultado = ResultadoVisita.Desfavorable, Observaciones = "   " }, CancellationToken.None));
    }

    [Fact]
    public async Task RegistrarResultadoAsync_CuandoFavorableEnFechaValida_GuardaResultado()
    {
        _visitaDA.Setup(x => x.ObtenerPorIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(new VisitaDomiciliaria
        {
            IdVisita = 7,
            Fecha = Ahora.AddHours(-1),
            Resultado = ResultadoVisita.Pendiente
        });
        _visitaDA.Setup(x => x.RegistrarResultadoAsync(7, ResultadoVisita.Favorable, "Patio amplio", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var sut = CrearSut();
        await sut.RegistrarResultadoAsync(7, new VisitaResultadoDTO { Resultado = ResultadoVisita.Favorable, Observaciones = "  Patio amplio  " }, CancellationToken.None);

        _visitaDA.Verify(x => x.RegistrarResultadoAsync(7, ResultadoVisita.Favorable, "Patio amplio", It.IsAny<CancellationToken>()), Times.Once);
    }
}
