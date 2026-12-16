using System.Net.Http.Json;
using Abstracciones.Tse;

namespace AdopcionWeb.Clients;

public class TseApiClient
{
    private readonly HttpClient _http;

    public TseApiClient(HttpClient http) => _http = http;

    public async Task<TsePersonaDto?> ObtenerAsync(string cedula, CancellationToken ct = default)
    {
        var resp = await _http.GetAsync($"api/tse/{Uri.EscapeDataString(cedula)}", ct);
        if (!resp.IsSuccessStatusCode)
            return null;

        return await resp.Content.ReadFromJsonAsync<TsePersonaDto>(cancellationToken: ct);
    }
}
