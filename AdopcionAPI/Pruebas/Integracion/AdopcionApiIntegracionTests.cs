using Abstracciones.Usuarios;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using static Abstracciones.Adoptantes.AdoptanteDtos;
using static Abstracciones.Animales.AnimalDtos;
using static Abstracciones.Solicitudes.SolicitudAdopcionDtos;

namespace Pruebas.Integracion;

public class AdopcionApiIntegracionTests : IClassFixture<AdopcionApiFactory>
{
    private static readonly JsonSerializerOptions JsonOpciones = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly AdopcionApiFactory _factory;

    public AdopcionApiIntegracionTests(AdopcionApiFactory factory) => _factory = factory;

    private async Task<string> ObtenerTokenAsync(HttpClient client, string correo, string password)
    {
        var resp = await client.PostAsJsonAsync("/api/auth/login", new LoginDto
        {
            Correo = correo,
            Password = password
        });
        resp.EnsureSuccessStatusCode();
        var sesion = await resp.Content.ReadFromJsonAsync<SesionDto>(JsonOpciones);
        Assert.NotNull(sesion);
        Assert.False(string.IsNullOrWhiteSpace(sesion!.Token));
        return sesion.Token;
    }

    [Fact]
    public async Task Salud_EndpointPublico_Retorna200Ok()
    {
        var client = _factory.CreateClient();

        var resp = await client.GetAsync("/salud");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var cuerpo = await resp.Content.ReadAsStringAsync();
        Assert.Contains("disponible", cuerpo, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CatalogoPublicoAnimales_SinAutenticacion_Retorna200YHeadersPaginacion()
    {
        var client = _factory.CreateClient();

        var resp = await client.GetAsync("/api/animales");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.True(resp.Headers.Contains("X-Total-Count"));
        var animales = await resp.Content.ReadFromJsonAsync<List<AnimalDto>>(JsonOpciones);
        Assert.NotNull(animales);
        Assert.Contains(animales!, a => a.Nombre == "Luna");
    }

    [Fact]
    public async Task Razas_ConETagEIfNoneMatch_Retorna304NotModified()
    {
        var client = _factory.CreateClient();

        var primera = await client.GetAsync("/api/razas");
        Assert.Equal(HttpStatusCode.OK, primera.StatusCode);
        Assert.NotNull(primera.Headers.ETag);

        var segundaReq = new HttpRequestMessage(HttpMethod.Get, "/api/razas");
        segundaReq.Headers.IfNoneMatch.Add(primera.Headers.ETag!);
        var segunda = await client.SendAsync(segundaReq);

        Assert.Equal(HttpStatusCode.NotModified, segunda.StatusCode);
    }

    [Fact]
    public async Task MinimalApi_ValidarCedulaConstraint_Acepta9DigitosYRechazaGuiones()
    {
        var client = _factory.CreateClient();

        // Ruta válida con [AllowAnonymous]: coincide con {cedula:cedulaCR}
        var valida = await client.GetAsync("/api/minimal/validar-cedula/112345678");
        Assert.Equal(HttpStatusCode.OK, valida.StatusCode);

        // Con token válido (para pasar la FallbackPolicy), la cédula con guiones no coincide con cedulaCR -> 404
        var token = await ObtenerTokenAsync(client, AdopcionApiFactory.CorreoAdmin, AdopcionApiFactory.ClaveAdmin);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var conGuiones = await client.GetAsync("/api/minimal/validar-cedula/1-1234-5678");
        Assert.Equal(HttpStatusCode.NotFound, conGuiones.StatusCode);
    }

    [Fact]
    public async Task Solicitudes_SinTokenJwt_Retorna401Unauthorized()
    {
        var client = _factory.CreateClient();

        var resp = await client.GetAsync("/api/solicitudes");

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task AuthLogin_ConClaveIncorrecta_Retorna401Unauthorized()
    {
        var client = _factory.CreateClient();

        var resp = await client.PostAsJsonAsync("/api/auth/login", new LoginDto
        {
            Correo = AdopcionApiFactory.CorreoAdmin,
            Password = "PasswordEquivocada!"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task Usuarios_AutorizacionPorRol_Voluntario403YAdmin200()
    {
        var clientVol = _factory.CreateClient();
        var tokenVol = await ObtenerTokenAsync(clientVol, AdopcionApiFactory.CorreoVoluntario, AdopcionApiFactory.ClaveAdmin);
        clientVol.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenVol);

        var respVol = await clientVol.GetAsync("/api/usuarios");
        Assert.Equal(HttpStatusCode.Forbidden, respVol.StatusCode);

        var clientAdmin = _factory.CreateClient();
        var tokenAdmin = await ObtenerTokenAsync(clientAdmin, AdopcionApiFactory.CorreoAdmin, AdopcionApiFactory.ClaveAdmin);
        clientAdmin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenAdmin);

        var respAdmin = await clientAdmin.GetAsync("/api/usuarios");
        Assert.Equal(HttpStatusCode.OK, respAdmin.StatusCode);
    }

    [Fact]
    public async Task FlujoAdopcion_CrearAdoptanteYSolicitud_GeneraBitacoraInicial()
    {
        var client = _factory.CreateClient();

        // 1. Registrar adoptante (público para formulario de adopción)
        var respAdoptante = await client.PostAsJsonAsync("/api/adoptantes", new AdoptanteCrearDTO
        {
            Identificacion = "109876543",
            Nombre = "María Rojas",
            Contacto = "maria@ejemplo.cr",
            OtrasMascotas = "Ninguna",
            TipoViviendaId = 1,
            Activo = true
        }, JsonOpciones);
        Assert.Equal(HttpStatusCode.Created, respAdoptante.StatusCode);
        var adoptante = await respAdoptante.Content.ReadFromJsonAsync<AdoptanteDto>(JsonOpciones);
        Assert.NotNull(adoptante);

        // 2. Crear solicitud de adopción para Luna (vacunada y disponible)
        var respSol = await client.PostAsJsonAsync("/api/solicitudes", new SolicitudCrearDTO
        {
            AnimalId = 1,
            AdoptanteId = adoptante!.IdAdoptante
        }, JsonOpciones);
        Assert.Equal(HttpStatusCode.Created, respSol.StatusCode);
        var solicitud = await respSol.Content.ReadFromJsonAsync<SolicitudDto>(JsonOpciones);
        Assert.NotNull(solicitud);
        Assert.Equal(Abstracciones.Solicitudes.EstadoSolicitud.Enviada, solicitud!.Estado);

        // 3. Autenticar como Admin y consultar la bitácora generada
        var tokenAdmin = await ObtenerTokenAsync(client, AdopcionApiFactory.CorreoAdmin, AdopcionApiFactory.ClaveAdmin);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenAdmin);

        var respBitacora = await client.GetAsync($"/api/solicitudes/{solicitud.IdSolicitud}/bitacora");
        Assert.Equal(HttpStatusCode.OK, respBitacora.StatusCode);
        var bitacora = await respBitacora.Content.ReadFromJsonAsync<List<BitacoraSolicitudDto>>(JsonOpciones);
        Assert.NotNull(bitacora);
        Assert.NotEmpty(bitacora!);
        Assert.Equal(Abstracciones.Solicitudes.EstadoSolicitud.Enviada, bitacora![0].EstadoNuevo);
    }
}
