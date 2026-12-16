using Abstracciones.Adoptantes;
using Abstracciones.Animales;
using Abstracciones.Excepciones;
using Abstracciones.Seguimientos;
using Abstracciones.Solicitudes;
using Abstracciones.Vacunas;
using Abstracciones.VisitasDomiciliarias;
using Flujo.Solicitudes;
using Microsoft.Extensions.Options;
using Moq;
using Pruebas.Helpers;
using static Abstracciones.Solicitudes.SolicitudAdopcionDtos;

namespace Pruebas.Unitarias;

public class SolicitudFlujoTests
{
    private static readonly DateTime Ahora = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

    private readonly Mock<ISolicitudDA> _solicitudDA = new();
    private readonly Mock<IAnimalDA> _animalDA = new();
    private readonly Mock<IAdoptanteDA> _adoptanteDA = new();
    private readonly Mock<IVacunacionDA> _vacunaDA = new();
    private readonly Mock<IVisitaDA> _visitaDA = new();
    private readonly RelojFijo _reloj = new(Ahora);
    private readonly ReglasAdopcionOpciones _reglas = new()
    {
        DiasEsperaTrasRechazo = 30,
        MaxAnimalesEnSeguimiento = 2
    };

    private SolicitudFlujo CrearSut() => new(
        _solicitudDA.Object,
        _animalDA.Object,
        _adoptanteDA.Object,
        _vacunaDA.Object,
        _visitaDA.Object,
        _reloj,
        Options.Create(_reglas));

    private static Animal AnimalDisponible(int id = 1) => new()
    {
        IdAnimal = id,
        Nombre = "Luna",
        Activo = true,
        Estado = EstadoAnimal.Disponible,
        Sexo = "Hembra",
        Tamanio = "Mediano",
        Esterilizado = "Sí",
        FechaNacimiento = new DateTime(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc)
    };

    private static Adoptante AdoptanteActivo(int id = 10) => new()
    {
        IdAdoptante = id,
        Identificacion = "112345678",
        Nombre = "Carlos Ruiz",
        Contacto = "carlos@ejemplo.cr",
        OtrasMascotas = "Ninguna",
        TipoViviendaId = 1,
        Activo = true
    };

    [Fact]
    public async Task CrearAsync_CuandoAnimalNoEstaDisponible_LanzaConflictoException()
    {
        var animal = AnimalDisponible();
        animal.Estado = EstadoAnimal.EnProceso;
        _animalDA.Setup(x => x.ObtenerPorIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(animal);
        _adoptanteDA.Setup(x => x.ObtenerPorIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(AdoptanteActivo());

        var sut = CrearSut();

        await Assert.ThrowsAsync<ConflictoException>(() =>
            sut.CrearAsync(new SolicitudCrearDTO { AnimalId = 1, AdoptanteId = 10 }, CancellationToken.None));
    }

    [Fact]
    public async Task CrearAsync_CuandoAnimalYaTieneSolicitudActiva_LanzaConflictoException()
    {
        _animalDA.Setup(x => x.ObtenerPorIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(AnimalDisponible());
        _adoptanteDA.Setup(x => x.ObtenerPorIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(AdoptanteActivo());
        _solicitudDA.Setup(x => x.ExisteActivaParaAnimalAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var sut = CrearSut();

        await Assert.ThrowsAsync<ConflictoException>(() =>
            sut.CrearAsync(new SolicitudCrearDTO { AnimalId = 1, AdoptanteId = 10 }, CancellationToken.None));
    }

    [Fact]
    public async Task CrearAsync_CuandoAnimalNoTieneVacunasObligatoriasAlDia_LanzaValidacionNegocioException()
    {
        _animalDA.Setup(x => x.ObtenerPorIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(AnimalDisponible());
        _adoptanteDA.Setup(x => x.ObtenerPorIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(AdoptanteActivo());
        _solicitudDA.Setup(x => x.ExisteActivaParaAnimalAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _vacunaDA.Setup(x => x.TieneVacunasObligatoriasAlDiaAsync(1, Ahora, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var sut = CrearSut();

        await Assert.ThrowsAsync<ValidacionNegocioException>(() =>
            sut.CrearAsync(new SolicitudCrearDTO { AnimalId = 1, AdoptanteId = 10 }, CancellationToken.None));
    }

    [Fact]
    public async Task CrearAsync_CuandoAdoptanteEnPeriodoDeEsperaTrasRechazo_LanzaValidacionNegocioException()
    {
        _animalDA.Setup(x => x.ObtenerPorIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(AnimalDisponible());
        _adoptanteDA.Setup(x => x.ObtenerPorIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(AdoptanteActivo());
        _solicitudDA.Setup(x => x.ExisteActivaParaAnimalAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _vacunaDA.Setup(x => x.TieneVacunasObligatoriasAlDiaAsync(1, Ahora, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _solicitudDA.Setup(x => x.UltimoRechazoAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(Ahora.AddDays(-10));

        var sut = CrearSut();

        await Assert.ThrowsAsync<ValidacionNegocioException>(() =>
            sut.CrearAsync(new SolicitudCrearDTO { AnimalId = 1, AdoptanteId = 10 }, CancellationToken.None));
    }

    [Fact]
    public async Task CrearAsync_CuandoAdoptanteAlcanzaTopeEnSeguimiento_LanzaValidacionNegocioException()
    {
        _animalDA.Setup(x => x.ObtenerPorIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(AnimalDisponible());
        _adoptanteDA.Setup(x => x.ObtenerPorIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(AdoptanteActivo());
        _solicitudDA.Setup(x => x.ExisteActivaParaAnimalAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _vacunaDA.Setup(x => x.TieneVacunasObligatoriasAlDiaAsync(1, Ahora, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _solicitudDA.Setup(x => x.UltimoRechazoAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync((DateTime?)null);
        _solicitudDA.Setup(x => x.ContarAnimalesEnSeguimientoAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(2);

        var sut = CrearSut();

        await Assert.ThrowsAsync<ValidacionNegocioException>(() =>
            sut.CrearAsync(new SolicitudCrearDTO { AnimalId = 1, AdoptanteId = 10 }, CancellationToken.None));
    }

    [Fact]
    public async Task CrearAsync_CuandoAnimalInactivo_LanzaValidacionNegocioException()
    {
        var animal = AnimalDisponible();
        animal.Activo = false;
        _animalDA.Setup(x => x.ObtenerPorIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(animal);
        _adoptanteDA.Setup(x => x.ObtenerPorIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(AdoptanteActivo());

        var sut = CrearSut();

        await Assert.ThrowsAsync<ValidacionNegocioException>(() =>
            sut.CrearAsync(new SolicitudCrearDTO { AnimalId = 1, AdoptanteId = 10 }, CancellationToken.None));
    }

    [Fact]
    public async Task CrearAsync_CuandoReglasSeCumplen_CreaSolicitudEnviadaYBitacoraInicial()
    {
        var animal = AnimalDisponible();
        var adoptante = AdoptanteActivo();

        _animalDA.Setup(x => x.ObtenerPorIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(animal);
        _adoptanteDA.Setup(x => x.ObtenerPorIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(adoptante);
        _solicitudDA.Setup(x => x.ExisteActivaParaAnimalAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _vacunaDA.Setup(x => x.TieneVacunasObligatoriasAlDiaAsync(1, Ahora, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _solicitudDA.Setup(x => x.UltimoRechazoAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync((DateTime?)null);
        _solicitudDA.Setup(x => x.ContarAnimalesEnSeguimientoAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(0);

        BitacoraSolicitud? bitacoraCapturada = null;
        _solicitudDA
            .Setup(x => x.AgregarAsync(It.IsAny<SolicitudAdopcion>(), It.IsAny<BitacoraSolicitud?>(), It.IsAny<CancellationToken>()))
            .Callback<SolicitudAdopcion, BitacoraSolicitud?, CancellationToken>((s, b, _) =>
            {
                s.IdSolicitud = 99;
                bitacoraCapturada = b;
            })
            .ReturnsAsync((SolicitudAdopcion s, BitacoraSolicitud? _, CancellationToken _) => s);

        _solicitudDA.Setup(x => x.ObtenerPorIdAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync(new SolicitudAdopcion
        {
            IdSolicitud = 99,
            AnimalId = 1,
            AdoptanteId = 10,
            FechaSolicitud = Ahora,
            Estado = EstadoSolicitud.Enviada,
            Animal = animal,
            Adoptante = adoptante
        });

        var sut = CrearSut();
        var dto = await sut.CrearAsync(new SolicitudCrearDTO { AnimalId = 1, AdoptanteId = 10 }, CancellationToken.None, "carlos@ejemplo.cr");

        Assert.Equal(99, dto.IdSolicitud);
        Assert.Equal(EstadoSolicitud.Enviada, dto.Estado);
        Assert.NotNull(bitacoraCapturada);
        Assert.Equal(EstadoSolicitud.Enviada, bitacoraCapturada!.EstadoNuevo);
        Assert.Equal("carlos@ejemplo.cr", bitacoraCapturada.UsuarioCorreo);
    }

    [Fact]
    public async Task CambiarEstadoAsync_TransicionInvalidaEnviadaAAprobada_LanzaConflictoException()
    {
        _solicitudDA.Setup(x => x.ObtenerPorIdAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(new SolicitudAdopcion
        {
            IdSolicitud = 5,
            Estado = EstadoSolicitud.Enviada
        });

        var sut = CrearSut();

        await Assert.ThrowsAsync<ConflictoException>(() =>
            sut.CambiarEstadoAsync(5, EstadoSolicitud.Aprobada, CancellationToken.None));
    }

    [Fact]
    public async Task CambiarEstadoAsync_DestinoVisitaProgramadaDirecto_LanzaConflictoException()
    {
        _solicitudDA.Setup(x => x.ObtenerPorIdAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(new SolicitudAdopcion
        {
            IdSolicitud = 5,
            Estado = EstadoSolicitud.EnRevision
        });

        var sut = CrearSut();

        await Assert.ThrowsAsync<ConflictoException>(() =>
            sut.CambiarEstadoAsync(5, EstadoSolicitud.VisitaProgramada, CancellationToken.None));
    }

    [Fact]
    public async Task CambiarEstadoAsync_AprobarSinVisitaFavorable_LanzaValidacionNegocioException()
    {
        _solicitudDA.Setup(x => x.ObtenerPorIdAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(new SolicitudAdopcion
        {
            IdSolicitud = 5,
            AnimalId = 1,
            AdoptanteId = 10,
            Estado = EstadoSolicitud.VisitaProgramada
        });
        _visitaDA.Setup(x => x.UltimoResultadoAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(ResultadoVisita.Desfavorable);

        var sut = CrearSut();

        await Assert.ThrowsAsync<ValidacionNegocioException>(() =>
            sut.CambiarEstadoAsync(5, EstadoSolicitud.Aprobada, CancellationToken.None));
    }

    [Fact]
    public async Task CambiarEstadoAsync_AprobarConVisitaFavorable_GeneraTresSeguimientosYAnimalEnSeguimiento()
    {
        _solicitudDA.Setup(x => x.ObtenerPorIdAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(new SolicitudAdopcion
        {
            IdSolicitud = 5,
            AnimalId = 1,
            AdoptanteId = 10,
            Estado = EstadoSolicitud.VisitaProgramada
        });
        _visitaDA.Setup(x => x.UltimoResultadoAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(ResultadoVisita.Favorable);
        _vacunaDA.Setup(x => x.TieneVacunasObligatoriasAlDiaAsync(1, Ahora, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _solicitudDA.Setup(x => x.ContarAnimalesEnSeguimientoAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(0);

        IReadOnlyList<SeguimientoPostAdopcion>? seguimientosCapturados = null;
        EstadoAnimal? estadoAnimalCapturado = null;
        _solicitudDA
            .Setup(x => x.CambiarEstadoAsync(
                5,
                EstadoSolicitud.Aprobada,
                It.IsAny<EstadoAnimal>(),
                Ahora,
                It.IsAny<IReadOnlyList<SeguimientoPostAdopcion>?>(),
                It.IsAny<BitacoraSolicitud?>(),
                It.IsAny<byte[]?>(),
                It.IsAny<CancellationToken>()))
            .Callback<int, EstadoSolicitud, EstadoAnimal, DateTime?, IReadOnlyList<SeguimientoPostAdopcion>?, BitacoraSolicitud?, byte[]?, CancellationToken>(
                (_, _, ea, _, segs, _, _, _) =>
                {
                    estadoAnimalCapturado = ea;
                    seguimientosCapturados = segs;
                })
            .ReturnsAsync(true);

        var sut = CrearSut();
        await sut.CambiarEstadoAsync(5, EstadoSolicitud.Aprobada, CancellationToken.None, "coord@adopta.cr");

        Assert.Equal(EstadoAnimal.EnSeguimiento, estadoAnimalCapturado);
        Assert.NotNull(seguimientosCapturados);
        Assert.Equal(3, seguimientosCapturados!.Count);
        Assert.Contains(seguimientosCapturados, s => s.Hito == HitoSeguimiento.Dias30 && s.FechaProgramada == Ahora.AddDays(30));
        Assert.Contains(seguimientosCapturados, s => s.Hito == HitoSeguimiento.Dias60 && s.FechaProgramada == Ahora.AddDays(60));
        Assert.Contains(seguimientosCapturados, s => s.Hito == HitoSeguimiento.Dias90 && s.FechaProgramada == Ahora.AddDays(90));
    }

    [Fact]
    public async Task CambiarEstadoAsync_RechazarSolicitud_DevuelveAnimalADisponibleYRegistraBitacora()
    {
        _solicitudDA.Setup(x => x.ObtenerPorIdAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(new SolicitudAdopcion
        {
            IdSolicitud = 5,
            AnimalId = 1,
            AdoptanteId = 10,
            Estado = EstadoSolicitud.EnRevision
        });

        BitacoraSolicitud? bitacoraCapturada = null;
        _solicitudDA
            .Setup(x => x.CambiarEstadoAsync(
                5,
                EstadoSolicitud.Rechazada,
                EstadoAnimal.Disponible,
                Ahora,
                null,
                It.IsAny<BitacoraSolicitud?>(),
                It.IsAny<byte[]?>(),
                It.IsAny<CancellationToken>()))
            .Callback<int, EstadoSolicitud, EstadoAnimal, DateTime?, IReadOnlyList<SeguimientoPostAdopcion>?, BitacoraSolicitud?, byte[]?, CancellationToken>(
                (_, _, _, _, _, b, _, _) => bitacoraCapturada = b)
            .ReturnsAsync(true);

        var sut = CrearSut();
        await sut.CambiarEstadoAsync(5, EstadoSolicitud.Rechazada, CancellationToken.None, "coord@adopta.cr", "Hogar sin cerramiento");

        Assert.NotNull(bitacoraCapturada);
        Assert.Equal("Hogar sin cerramiento", bitacoraCapturada!.Comentario);
        Assert.Equal(EstadoSolicitud.Rechazada, bitacoraCapturada.EstadoNuevo);
    }
}
