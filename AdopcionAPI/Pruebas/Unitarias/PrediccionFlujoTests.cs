using Abstracciones.Adoptantes;
using Abstracciones.Animales;
using Abstracciones.Excepciones;
using Abstracciones.ML;
using Abstracciones.Razas;
using Abstracciones.Solicitudes;
using Abstracciones.TiposViviendas;
using Flujo.ML;
using Moq;
using Pruebas.Helpers;
using static Abstracciones.ML.MlDtos;

namespace Pruebas.Unitarias;

public class PrediccionFlujoTests
{
    private static readonly DateTime Ahora = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

    private readonly Mock<IPrediccionDA> _prediccionDA = new();
    private readonly Mock<IModeloAdopcion> _modelo = new();
    private readonly Mock<IAnimalDA> _animalDA = new();
    private readonly Mock<IAdoptanteDA> _adoptanteDA = new();
    private readonly Mock<ISolicitudDA> _solicitudDA = new();
    private readonly MlOpciones _opc = new()
    {
        MinFilasEntrenamiento = 20,
        MinFilasPorClase = 5,
        UmbralFavorable = 0.75f,
        UmbralRiesgo = 0.45f
    };

    private PrediccionFlujo CrearSut() => new(
        _prediccionDA.Object,
        _modelo.Object,
        _animalDA.Object,
        _adoptanteDA.Object,
        _solicitudDA.Object,
        new RelojFijo(Ahora),
        _opc);

    [Fact]
    public async Task PredecirParAsync_SinModeloEntrenado_LanzaConflictoException()
    {
        _modelo.SetupGet(x => x.Info).Returns((ModeloInfo?)null);

        var sut = CrearSut();

        await Assert.ThrowsAsync<ConflictoException>(() =>
            sut.PredecirParAsync(1, 2, CancellationToken.None));
    }

    [Fact]
    public async Task EntrenarAsync_DatosRealesInsuficientes_LanzaValidacionNegocioException()
    {
        _prediccionDA.Setup(x => x.ObtenerHistoricoAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<DatoHistorico>());

        var sut = CrearSut();

        await Assert.ThrowsAsync<ValidacionNegocioException>(() =>
            sut.EntrenarAsync(new EntrenarDTO { Origen = OrigenDatos.Real }, CancellationToken.None));
    }

    [Theory]
    [InlineData(0.88f, NivelPrediccion.Favorable)]
    [InlineData(0.60f, NivelPrediccion.Intermedio)]
    [InlineData(0.25f, NivelPrediccion.AltoRiesgo)]
    public async Task PredecirParAsync_ClasificaNivelSegunUmbralesYAgregaAdvertenciaSintetica(
        float probabilidad, NivelPrediccion nivelEsperado)
    {
        var metricas = new MetricasModelo(0.88, 0.85, 0.80, 0.87, 0.90, 0.88, 0.78, 0.72, new MatrizConfusion(30, 2, 4, 4));
        var info = new ModeloInfo("v1", Ahora, OrigenDatos.Sintetico.ToString(), "FastTree", 160, 40, 0.80, metricas, Array.Empty<ImportanciaVariable>());
        _modelo.SetupGet(x => x.Info).Returns(info);
        _modelo.Setup(x => x.Predecir(It.IsAny<AdopcionFeatures>())).Returns((probabilidad, info));

        _animalDA.Setup(x => x.ObtenerPorIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(new Animal
        {
            IdAnimal = 1,
            Nombre = "Luna",
            Sexo = "Hembra",
            Tamanio = "Mediano",
            Esterilizado = "Sí",
            FechaNacimiento = Ahora.AddYears(-3),
            Raza = new Raza { IdRaza = 1, Nombre = "Mestizo" }
        });
        _adoptanteDA.Setup(x => x.ObtenerPorIdAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync(new Adoptante
        {
            IdAdoptante = 2,
            Identificacion = "112345678",
            Nombre = "Sofía",
            Contacto = "sofia@cr.com",
            OtrasMascotas = "Ninguna",
            TipoViviendaId = 1,
            TipoVivienda = new TipoVivienda { IdTipoVivienda = 1, Nombre = "Casa con patio", Descripcion = "Patio cerrado" }
        });

        var sut = CrearSut();
        var resultado = await sut.PredecirParAsync(1, 2, CancellationToken.None);

        Assert.Equal(nivelEsperado, resultado.Nivel);
        Assert.NotNull(resultado.Advertencia);
        Assert.Equal(Math.Round(probabilidad * 100, 1), resultado.Puntaje);
    }
}
