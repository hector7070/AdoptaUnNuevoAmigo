using Abstracciones.Adoptantes;
using Abstracciones.Animales;
using Abstracciones.Excepciones;
using Abstracciones.Modelos;
using Abstracciones.Razas;
using Abstracciones.TiposViviendas;
using Abstracciones.Usuarios;
using Flujo.Adoptantes;
using Flujo.Animales;
using Flujo.Usuarios;
using Moq;
using Pruebas.Helpers;
using static Abstracciones.Adoptantes.AdoptanteDtos;
using static Abstracciones.Animales.AnimalDtos;

namespace Pruebas.Unitarias;

public class CatalogoYUsuariosFlujoTests
{
    private static readonly DateTime Ahora = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task AnimalFlujo_CrearAsync_CuandoRazaNoExiste_LanzaValidacionNegocioException()
    {
        var animalDA = new Mock<IAnimalDA>();
        var razaDA = new Mock<IRazaDA>();
        razaDA.Setup(x => x.ObtenerPorIdAsync(999, It.IsAny<CancellationToken>())).ReturnsAsync((Raza?)null);

        var sut = new AnimalFlujo(animalDA.Object, new RelojFijo(Ahora), razaDA.Object);

        await Assert.ThrowsAsync<ValidacionNegocioException>(() =>
            sut.CrearAsync(new AnimalCrearDTO
            {
                Nombre = "Max",
                RazaId = 999,
                Sexo = "Macho",
                Tamanio = "Grande",
                Esterilizado = "Sí",
                FechaNacimiento = Ahora.AddYears(-2)
            }, CancellationToken.None));
    }

    [Fact]
    public async Task AnimalFlujo_CrearAsync_CuandoRazaExiste_CreaAnimalConCamposNormalizados()
    {
        var animalDA = new Mock<IAnimalDA>();
        var razaDA = new Mock<IRazaDA>();
        razaDA.Setup(x => x.ObtenerPorIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(new Raza { IdRaza = 1, Nombre = "Labrador" });

        animalDA.Setup(x => x.AgregarAsync(It.IsAny<Animal>(), It.IsAny<CancellationToken>()))
            .Callback<Animal, CancellationToken>((a, _) => a.IdAnimal = 42)
            .ReturnsAsync((Animal a, CancellationToken _) => a);
        animalDA.Setup(x => x.ObtenerPorIdAsync(42, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Animal
            {
                IdAnimal = 42,
                Nombre = "Max",
                RazaId = 1,
                Sexo = "Macho",
                Tamanio = "Grande",
                Esterilizado = "Sí",
                FechaNacimiento = Ahora.AddYears(-2),
                Raza = new Raza { IdRaza = 1, Nombre = "Labrador" }
            });

        var sut = new AnimalFlujo(animalDA.Object, new RelojFijo(Ahora), razaDA.Object);

        var dto = await sut.CrearAsync(new AnimalCrearDTO
        {
            Nombre = "  Max  ",
            RazaId = 1,
            Sexo = " Macho ",
            Tamanio = " Grande ",
            Esterilizado = " Sí ",
            FechaNacimiento = Ahora.AddYears(-2)
        }, CancellationToken.None);

        Assert.Equal(42, dto.IdAnimal);
        Assert.Equal("Max", dto.Nombre);
        Assert.Equal("Labrador", dto.RazaNombre);
    }

    [Fact]
    public async Task AdoptanteFlujo_CrearAsync_CuandoTipoViviendaNoExiste_LanzaValidacionNegocioException()
    {
        var adoptanteDA = new Mock<IAdoptanteDA>();
        var viviendaDA = new Mock<ITipoViviendaDA>();
        viviendaDA.Setup(x => x.ObtenerPorIdAsync(55, It.IsAny<CancellationToken>())).ReturnsAsync((TipoVivienda?)null);

        var sut = new AdoptanteFlujo(adoptanteDA.Object, viviendaDA.Object, new RelojFijo(Ahora));

        await Assert.ThrowsAsync<ValidacionNegocioException>(() =>
            sut.CrearAsync(new AdoptanteCrearDTO
            {
                Identificacion = "112345678",
                Nombre = "Ana Pérez",
                Contacto = "ana@cr.com",
                OtrasMascotas = "Ninguna",
                TipoViviendaId = 55
            }, CancellationToken.None));
    }

    [Fact]
    public async Task UsuarioFlujo_CrearAsync_CorreoDuplicado_LanzaConflictoException()
    {
        var usuarioDA = new Mock<IUsuarioDA>();
        usuarioDA.Setup(x => x.ExisteCorreoAsync("admin@adopta.cr", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var sut = new UsuarioFlujo(usuarioDA.Object);

        await Assert.ThrowsAsync<ConflictoException>(() =>
            sut.CrearAsync(new UsuarioCrearDto
            {
                Nombre = "Admin",
                ApellidoPaterno = "Uno",
                Correo = " ADMIN@adopta.cr ",
                NombreUsuario = "admin1",
                Password = "Password123!",
                Rol = RolUsuario.Administrador
            }, CancellationToken.None));
    }

    [Fact]
    public async Task UsuarioFlujo_CambiarRolAsync_ActualizaRolYRetornaDto()
    {
        var existente = new Usuario
        {
            IdUsuario = 3,
            Nombre = "Sofía",
            ApellidoPaterno = "Mora",
            Correo = "sofia@adopta.cr",
            NombreUsuario = "smora",
            Rol = RolUsuario.Voluntario,
            Activo = true
        };

        var usuarioDA = new Mock<IUsuarioDA>();
        usuarioDA.Setup(x => x.ObtenerPorIdAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync(existente);
        usuarioDA.Setup(x => x.GuardarCambiosAsync(existente, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var sut = new UsuarioFlujo(usuarioDA.Object);
        var dto = await sut.CambiarRolAsync(3, RolUsuario.Coordinador, CancellationToken.None);

        Assert.Equal("Coordinador", dto.Rol);
        usuarioDA.Verify(x => x.GuardarCambiosAsync(It.Is<Usuario>(u => u.Rol == RolUsuario.Coordinador), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UsuarioFlujo_CambiarRolAsync_UsuarioInexistente_LanzaNoEncontradoException()
    {
        var usuarioDA = new Mock<IUsuarioDA>();
        usuarioDA.Setup(x => x.ObtenerPorIdAsync(999, It.IsAny<CancellationToken>())).ReturnsAsync((Usuario?)null);

        var sut = new UsuarioFlujo(usuarioDA.Object);

        await Assert.ThrowsAsync<NoEncontradoException>(() =>
            sut.CambiarRolAsync(999, RolUsuario.Veterinario, CancellationToken.None));
    }

    [Fact]
    public async Task AutenticacionFlujo_IniciarSesionAsync_CredencialesValidas_RetornaSesionConToken()
    {
        var usuario = new Usuario
        {
            IdUsuario = 1,
            Nombre = "Administrador",
            Correo = "admin@adopta.cr",
            ContraseniaHash = HasherPassword.Hashear("Secreta2026!"),
            Rol = RolUsuario.Administrador,
            Activo = true
        };

        var usuarioDA = new Mock<IUsuarioDA>();
        usuarioDA.Setup(x => x.ObtenerPorCorreoAsync("admin@adopta.cr", It.IsAny<CancellationToken>())).ReturnsAsync(usuario);

        var expira = Ahora.AddHours(1);
        var generador = new Mock<IGeneradorToken>();
        generador.Setup(x => x.Generar(usuario)).Returns(("jwt-token-valido", expira));

        var sut = new AutenticacionFlujo(usuarioDA.Object, generador.Object);
        var sesion = await sut.IniciarSesionAsync(new LoginDto { Correo = "ADMIN@adopta.cr", Password = "Secreta2026!" }, CancellationToken.None);

        Assert.Equal("jwt-token-valido", sesion.Token);
        Assert.Equal("Administrador", sesion.Rol);
    }

    [Fact]
    public async Task AutenticacionFlujo_IniciarSesionAsync_PasswordIncorrecta_LanzaCredencialesInvalidasException()
    {
        var usuario = new Usuario
        {
            IdUsuario = 1,
            Nombre = "Administrador",
            Correo = "admin@adopta.cr",
            ContraseniaHash = HasherPassword.Hashear("Secreta2026!"),
            Rol = RolUsuario.Administrador,
            Activo = true
        };

        var usuarioDA = new Mock<IUsuarioDA>();
        usuarioDA.Setup(x => x.ObtenerPorCorreoAsync("admin@adopta.cr", It.IsAny<CancellationToken>())).ReturnsAsync(usuario);

        var sut = new AutenticacionFlujo(usuarioDA.Object, Mock.Of<IGeneradorToken>());

        await Assert.ThrowsAsync<CredencialesInvalidasException>(() =>
            sut.IniciarSesionAsync(new LoginDto { Correo = "admin@adopta.cr", Password = "Incorrecta!" }, CancellationToken.None));
    }
}
