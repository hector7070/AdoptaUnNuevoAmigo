using System.Net;
using System.Net.Http.Json;
using Abstracciones.Tse;

namespace AdopcionAPI.Servicios;

public class TseCliente : ITseCliente
{
    private readonly HttpClient _http;

    public TseCliente(HttpClient http) => _http = http;

    public async Task<TsePersonaDto?> ObtenerPorCedulaAsync(string cedula, CancellationToken ct = default)
    {
        if (_http.BaseAddress is null)
            throw new HttpRequestException("Tse:UrlBase no está configurado.");

        var resp = await _http.GetAsync($"api/tse/{Uri.EscapeDataString(cedula)}", ct);
        if (resp.StatusCode == HttpStatusCode.NotFound)
            return null;

        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadFromJsonAsync<TsePersonaDto>(cancellationToken: ct);
    }
}
