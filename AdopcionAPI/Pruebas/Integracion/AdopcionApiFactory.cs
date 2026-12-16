using Abstracciones.Animales;
using Abstracciones.Especies;
using Abstracciones.Modelos;
using Abstracciones.Razas;
using Abstracciones.TiposVacunas;
using Abstracciones.TiposViviendas;
using Abstracciones.Usuarios;
using Abstracciones.Vacunas;
using DA.Contexto.AdopcionContexto;
using DA.Contexto.UsuarioContexto;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Pruebas.Integracion;

/// <summary>
/// Fábrica de integración para AdopcionAPI usando EF Core InMemory y configuración JWT de pruebas.
/// Permite ejecutar pruebas HTTP reales sin depender de SQL Server ni LocalDB (compatible con CI Linux).
/// </summary>
public sealed class AdopcionApiFactory : WebApplicationFactory<Program>
{
    public const string ClaveAdmin = "Pruebas2026!";
    public const string CorreoAdmin = "admin.test@adopta.cr";
    public const string CorreoVoluntario = "voluntario.test@adopta.cr";

    private readonly string _dbNameAdopcion = $"AdopcionTest_{Guid.NewGuid():N}";
    private readonly string _dbNameUsuarios = $"UsuariosTest_{Guid.NewGuid():N}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // UseSetting inyecta configuración antes de que Program.cs lea builder.Configuration
        builder.UseSetting("Base:MigrarAlIniciar", "false");
        builder.UseSetting("Seguridad:Exigir", "true");
        builder.UseSetting("Jwt:Clave", "ClaveSuperSecretaDeIntegracionParaPruebas2026!!");
        builder.UseSetting("Jwt:Emisor", "AdopcionAPI");
        builder.UseSetting("Jwt:Audiencia", "AdopcionClientes");
        builder.UseSetting("Jwt:DuracionMinutos", "60");
        builder.UseSetting("ConnectionStrings:AdopcionDB", "Server=(localdb)\\mssqllocaldb;Database=NoUsadaEnPruebas;");

        builder.ConfigureServices(services =>
        {
            // Remueve los registros SqlServer originales (EF Core 9/10 registra tanto DbContextOptions como IDbContextOptionsConfiguration)
            services.RemoveAll<DbContextOptions<AdopcionContexto>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AdopcionContexto>>();
            services.RemoveAll<DbContextOptions<UsuarioContexto>>();
            services.RemoveAll<IDbContextOptionsConfiguration<UsuarioContexto>>();

            // Evita que el BackgroundService ejecute ciclos contra el contexto durante pruebas HTTP
            services.RemoveAll<IHostedService>();

            services.AddDbContext<AdopcionContexto>(o => o.UseInMemoryDatabase(_dbNameAdopcion));
            services.AddDbContext<UsuarioContexto>(o => o.UseInMemoryDatabase(_dbNameUsuarios));

            using var sp = services.BuildServiceProvider();
            using var scope = sp.CreateScope();

            var adopcionCtx = scope.ServiceProvider.GetRequiredService<AdopcionContexto>();
            adopcionCtx.Database.EnsureCreated();
            SembrarDominio(adopcionCtx);

            var usuarioCtx = scope.ServiceProvider.GetRequiredService<UsuarioContexto>();
            usuarioCtx.Database.EnsureCreated();
            SembrarUsuarios(usuarioCtx);
        });
    }

    private static void SembrarDominio(AdopcionContexto ctx)
    {
        if (ctx.Especies.Any()) return;

        var especie = new Especie
        {
            IdEspecie = 1,
            Nombre = "Perro",
            Descripcion = "Canino doméstico",
            Activo = true,
            FechaRegistro = DateTime.UtcNow
        };
        var raza = new Raza
        {
            IdRaza = 1,
            Nombre = "Labrador",
            Descripcion = "Amigable y activo",
            EspecieId = 1,
            FechaRegistro = DateTime.UtcNow
        };
        var vivienda = new TipoVivienda
        {
            IdTipoVivienda = 1,
            Nombre = "Casa con patio",
            Descripcion = "Vivienda con espacio cerrado",
            Activo = true,
            FechaRegistro = DateTime.UtcNow
        };
        var vacunaObligatoria = new TipoVacuna
        {
            IdTipoVacuna = 1,
            Nombre = "Rabia",
            Obligatoria = true,
            Activo = true
        };
        var animal = new Animal
        {
            IdAnimal = 1,
            Nombre = "Luna",
            RazaId = 1,
            FechaNacimiento = DateTime.UtcNow.AddYears(-2),
            Sexo = "Hembra",
            Tamanio = "Mediano",
            Esterilizado = "Sí",
            Activo = true,
            Estado = EstadoAnimal.Disponible,
            Descripcion = "Perra rescatada lista para adopción."
        };
        var vacunacion = new Vacunacion
        {
            IdVacunacion = 1,
            AnimalId = 1,
            TipoVacunaId = 1,
            Fecha = DateTime.UtcNow.AddMonths(-2),
            ProximaDosis = DateTime.UtcNow.AddMonths(10)
        };

        ctx.Especies.Add(especie);
        ctx.Razas.Add(raza);
        ctx.TiposViviendas.Add(vivienda);
        ctx.TiposVacunas.Add(vacunaObligatoria);
        ctx.Animales.Add(animal);
        ctx.Vacunaciones.Add(vacunacion);
        ctx.SaveChanges();
    }

    private static void SembrarUsuarios(UsuarioContexto ctx)
    {
        if (ctx.Usuarios.Any()) return;

        var hash = HasherPassword.Hashear(ClaveAdmin);
        ctx.Usuarios.AddRange(
            new Usuario
            {
                Nombre = "Admin",
                ApellidoPaterno = "Pruebas",
                Correo = CorreoAdmin,
                NombreUsuario = "admin_test",
                ContraseniaHash = hash,
                Rol = RolUsuario.Administrador,
                Activo = true
            },
            new Usuario
            {
                Nombre = "Voluntario",
                ApellidoPaterno = "Pruebas",
                Correo = CorreoVoluntario,
                NombreUsuario = "vol_test",
                ContraseniaHash = hash,
                Rol = RolUsuario.Voluntario,
                Activo = true
            });
        ctx.SaveChanges();
    }
}
