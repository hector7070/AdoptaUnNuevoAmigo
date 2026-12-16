using Abstracciones.Animales;
using Abstracciones.Excepciones;
using Abstracciones.Seguimientos;
using Abstracciones.Solicitudes;
using Flujo.Seguimientos;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Pruebas.Helpers;
using static Abstracciones.Seguimientos.SeguimientoDtos;

namespace Pruebas.Unitarias;

public class SeguimientoFlujoTests
{
    private static readonly DateTime Ahora = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly Mock<ISeguimientoDA> _da = new();
    private readonly RelojFijo _reloj = new(Ahora);

    private SeguimientoFlujo CrearSut() => new(_da.Object, _reloj);

    private static SeguimientoPostAdopcion SeguimientoBase(HitoSeguimiento hito, DateTime fechaProgramada) => new()
    {
        IdSeguimiento = 15,
        SolicitudId = 5,
        Hito = hito,
        FechaProgramada = fechaProgramada,
        Estado = EstadoSeguimiento.Pendiente,
        Solicitud = new SolicitudAdopcion
        {
            IdSolicitud = 5,
            AnimalId = 3,
            Animal = new Animal
            {
                IdAnimal = 3,
                Nombre = "Caramelo",
                Estado = EstadoAnimal.EnSeguimiento,
                Sexo = "Macho",
                Tamanio = "Pequeño",
                Esterilizado = "Sí"
            }
        }
    };

    [Fact]
    public async Task RegistrarResultadoAsync_AntesDeFechaProgramada_LanzaValidacionNegocioException()
    {
        _da.Setup(x => x.ObtenerPorIdAsync(15, It.IsAny<CancellationToken>()))
            .ReturnsAsync(SeguimientoBase(HitoSeguimiento.Dias30, Ahora.AddDays(5)));

        var sut = CrearSut();

        await Assert.ThrowsAsync<ValidacionNegocioException>(() =>
            sut.RegistrarResultadoAsync(15, new SeguimientoResultadoDTO { Favorable = true }, CancellationToken.None));
    }

    [Fact]
    public async Task RegistrarResultadoAsync_DesfavorableSinObservaciones_LanzaValidacionNegocioException()
    {
        _da.Setup(x => x.ObtenerPorIdAsync(15, It.IsAny<CancellationToken>()))
            .ReturnsAsync(SeguimientoBase(HitoSeguimiento.Dias30, Ahora.AddDays(-1)));

        var sut = CrearSut();

        await Assert.ThrowsAsync<ValidacionNegocioException>(() =>
            sut.RegistrarResultadoAsync(15, new SeguimientoResultadoDTO { Favorable = false, Observaciones = "" }, CancellationToken.None));
    }

    [Fact]
    public async Task RegistrarResultadoAsync_Hito30Favorable_NoCierraAdopcionNiGeneraEvento()
    {
        _da.Setup(x => x.ObtenerPorIdAsync(15, It.IsAny<CancellationToken>()))
            .ReturnsAsync(SeguimientoBase(HitoSeguimiento.Dias30, Ahora.AddDays(-1)));
        _da.Setup(x => x.RegistrarResultadoAsync(15, EstadoSeguimiento.Favorable, "Bien adaptado", Ahora, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var sut = CrearSut();
        await sut.RegistrarResultadoAsync(15, new SeguimientoResultadoDTO { Favorable = true, Observaciones = "Bien adaptado" }, CancellationToken.None);

        _da.Verify(x => x.RegistrarResultadoAsync(15, EstadoSeguimiento.Favorable, "Bien adaptado", Ahora, null, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RegistrarResultadoAsync_Hito90Favorable_MarcaAnimalAdoptadoYCreaEventoDefinitivo()
    {
        _da.Setup(x => x.ObtenerPorIdAsync(15, It.IsAny<CancellationToken>()))
            .ReturnsAsync(SeguimientoBase(HitoSeguimiento.Dias90, Ahora.AddDays(-1)));

        EstadoAnimal? estadoCapturado = null;
        EventoAdopcion? eventoCapturado = null;
        _da.Setup(x => x.RegistrarResultadoAsync(15, EstadoSeguimiento.Favorable, It.IsAny<string?>(), Ahora,
                It.IsAny<EstadoAnimal?>(), It.IsAny<EventoAdopcion?>(), It.IsAny<CancellationToken>()))
            .Callback<int, EstadoSeguimiento, string?, DateTime, EstadoAnimal?, EventoAdopcion?, CancellationToken>(
                (_, _, _, _, ea, ev, _) => { estadoCapturado = ea; eventoCapturado = ev; })
            .ReturnsAsync(true);

        var sut = CrearSut();
        await sut.RegistrarResultadoAsync(15, new SeguimientoResultadoDTO { Favorable = true, Observaciones = "Excelente" }, CancellationToken.None);

        Assert.Equal(EstadoAnimal.Adoptado, estadoCapturado);
        Assert.NotNull(eventoCapturado);
        Assert.Equal(TipoEventoAdopcion.AdopcionDefinitiva, eventoCapturado!.Tipo);
    }

    [Fact]
    public async Task RegistrarResultadoAsync_Hito90Desfavorable_RevierteAnimalADisponibleYCreaEventoFallido()
    {
        _da.Setup(x => x.ObtenerPorIdAsync(15, It.IsAny<CancellationToken>()))
            .ReturnsAsync(SeguimientoBase(HitoSeguimiento.Dias90, Ahora.AddDays(-1)));

        EstadoAnimal? estadoCapturado = null;
        EventoAdopcion? eventoCapturado = null;
        _da.Setup(x => x.RegistrarResultadoAsync(15, EstadoSeguimiento.Desfavorable, "Familia se mudó", Ahora,
                It.IsAny<EstadoAnimal?>(), It.IsAny<EventoAdopcion?>(), It.IsAny<CancellationToken>()))
            .Callback<int, EstadoSeguimiento, string?, DateTime, EstadoAnimal?, EventoAdopcion?, CancellationToken>(
                (_, _, _, _, ea, ev, _) => { estadoCapturado = ea; eventoCapturado = ev; })
            .ReturnsAsync(true);

        var sut = CrearSut();
        await sut.RegistrarResultadoAsync(15, new SeguimientoResultadoDTO { Favorable = false, Observaciones = "Familia se mudó" }, CancellationToken.None);

        Assert.Equal(EstadoAnimal.Disponible, estadoCapturado);
        Assert.NotNull(eventoCapturado);
        Assert.Equal(TipoEventoAdopcion.AdopcionFallida, eventoCapturado!.Tipo);
    }

    [Fact]
    public async Task VencimientosFlujo_ProcesarAsync_EscalaAlertasYContinuaSiUnaFalla()
    {
        var alerta1 = new AlertaSeguimiento { IdAlerta = 1, Mensaje = "A1" };
        var alerta2 = new AlertaSeguimiento { IdAlerta = 2, Mensaje = "A2" };

        _da.Setup(x => x.MarcarVencidosYCrearAlertasAsync(Ahora, It.IsAny<CancellationToken>())).ReturnsAsync(2);
        _da.Setup(x => x.ObtenerAlertasSinEscalarAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { alerta1, alerta2 });

        var notificador = new Mock<INotificadorCoordinador>();
        notificador.Setup(x => x.NotificarAsync(alerta1, It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("SMTP caído"));
        notificador.Setup(x => x.NotificarAsync(alerta2, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var sut = new VencimientosSeguimientoFlujo(_da.Object, notificador.Object, _reloj, NullLogger<VencimientosSeguimientoFlujo>.Instance);

        var nuevos = await sut.ProcesarAsync(CancellationToken.None);

        Assert.Equal(2, nuevos);
        _da.Verify(x => x.MarcarEscaladaAsync(1, Ahora, It.IsAny<CancellationToken>()), Times.Never);
        _da.Verify(x => x.MarcarEscaladaAsync(2, Ahora, It.IsAny<CancellationToken>()), Times.Once);
    }
}
