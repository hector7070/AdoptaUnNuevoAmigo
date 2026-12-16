using Abstracciones.Animales;
using Abstracciones.TiposVacunas;
using Abstracciones.Vacunas;
using Flujo.VacunacionFlujo;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Pruebas.Helpers;

namespace Pruebas.Unitarias;

public class AlertasVacunasFlujoTests
{
    [Fact]
    public async Task ProcesarProximasAVencerAsync_EmiteAlertaYEvitaDuplicadosEnCicloConsecutivo()
    {
        var ahora = new DateTime(2027, 3, 10, 10, 0, 0, DateTimeKind.Utc);
        var vacuna = new Vacunacion
        {
            IdVacunacion = 501,
            AnimalId = 9001,
            TipoVacunaId = 77,
            Fecha = ahora.AddMonths(-11),
            ProximaDosis = ahora.AddDays(3),
            Animal = new Animal { IdAnimal = 9001, Nombre = "Toby", Sexo = "Macho", Tamanio = "Mediano", Esterilizado = "Sí" },
            TipoVacuna = new TipoVacuna { IdTipoVacuna = 77, Nombre = "Rabia", Obligatoria = true }
        };

        var da = new Mock<IVacunacionDA>();
        da.Setup(x => x.ObtenerProximasAVencerAsync(ahora, ahora.AddDays(7), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { vacuna });

        var sut = new AlertasVacunasFlujo(da.Object, new RelojFijo(ahora), NullLogger<AlertasVacunasFlujo>.Instance);

        var primerCiclo = await sut.ProcesarProximasAVencerAsync(7, CancellationToken.None);
        var segundoCiclo = await sut.ProcesarProximasAVencerAsync(7, CancellationToken.None);

        Assert.Equal(1, primerCiclo);
        Assert.Equal(0, segundoCiclo);
    }

    [Fact]
    public async Task ProcesarProximasAVencerAsync_SinVacunasProximas_RetornaCero()
    {
        var ahora = new DateTime(2027, 4, 1, 10, 0, 0, DateTimeKind.Utc);
        var da = new Mock<IVacunacionDA>();
        da.Setup(x => x.ObtenerProximasAVencerAsync(ahora, ahora.AddDays(7), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Vacunacion>());

        var sut = new AlertasVacunasFlujo(da.Object, new RelojFijo(ahora), NullLogger<AlertasVacunasFlujo>.Instance);

        var cantidad = await sut.ProcesarProximasAVencerAsync(7, CancellationToken.None);

        Assert.Equal(0, cantidad);
    }
}
