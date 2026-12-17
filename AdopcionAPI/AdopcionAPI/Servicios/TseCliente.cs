using System.Net;
using System.Text.Json;
using Abstracciones.Tse;

namespace AdopcionAPI.Servicios;

public class TseCliente : ITseCliente
{
    private readonly HttpClient _http;
    private readonly string _ruta;

    public TseCliente(HttpClient http, IConfiguration configuracion)
    {
        _http = http;
        _ruta = configuracion["Tse:Ruta"] ?? "cedulas/{cedula}";
    }

    public async Task<TsePersonaDto?> ObtenerPorCedulaAsync(string cedula, CancellationToken ct = default)
    {
        if (_http.BaseAddress is null)
            throw new HttpRequestException("Tse:UrlBase no está configurado.");

        var ruta = _ruta.Replace("{cedula}", Uri.EscapeDataString(cedula));
        using var resp = await _http.GetAsync(ruta, ct);
        if (resp.StatusCode == HttpStatusCode.NotFound)
            return null;

        resp.EnsureSuccessStatusCode();

        await using var stream = await resp.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        var root = doc.RootElement;

        // Respuesta de apis.gometa.org: { "results": [ { "fullname": "...", "cedula": "..." } ] }
        if (root.TryGetProperty("results", out var results) &&
            results.ValueKind == JsonValueKind.Array)
        {
            if (results.GetArrayLength() == 0)
                return null;

            var persona = results[0];
            var nombre = GetString(persona, "fullname")
                         ?? GetString(persona, "nombre")
                         ?? UnirNombre(persona);
            if (string.IsNullOrWhiteSpace(nombre))
                return null;

            return new TsePersonaDto(GetString(persona, "cedula") ?? cedula, nombre);
        }

        // Respuesta directa esperada de un TSE propio: { "cedula": "...", "nombre": "..." }
        var nombreDirecto = GetString(root, "nombre");
        if (string.IsNullOrWhiteSpace(nombreDirecto))
            return null;

        return new TsePersonaDto(GetString(root, "cedula") ?? cedula, nombreDirecto);
    }

    private static string UnirNombre(JsonElement persona)
    {
        var partes = new[]
        {
            GetString(persona, "firstname"),
            GetString(persona, "firstname2"),
            GetString(persona, "lastname1"),
            GetString(persona, "lastname2")
        };
        return string.Join(" ", partes.Where(p => !string.IsNullOrWhiteSpace(p))).Trim();
    }

    private static string? GetString(JsonElement obj, string propiedad)
    {
        if (obj.ValueKind != JsonValueKind.Object)
            return null;

        foreach (var p in obj.EnumerateObject())
        {
            if (!string.Equals(p.Name, propiedad, StringComparison.OrdinalIgnoreCase))
                continue;

            return p.Value.ValueKind == JsonValueKind.String
                ? p.Value.GetString()?.Trim()
                : null;
        }

        return null;
    }
}
