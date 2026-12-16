namespace Abstracciones.Tse;

public record TsePersonaDto(string Cedula, string Nombre);

public interface ITseCliente
{
    Task<TsePersonaDto?> ObtenerPorCedulaAsync(string cedula, CancellationToken ct = default);
}
