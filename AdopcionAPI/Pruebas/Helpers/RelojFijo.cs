namespace Pruebas.Helpers;

/// <summary>
/// TimeProvider determinista para probar reglas temporales sin depender del reloj del sistema.
/// </summary>
public sealed class RelojFijo : TimeProvider
{
    private DateTimeOffset _ahora;

    public RelojFijo(DateTime utcAhora)
        => _ahora = new DateTimeOffset(DateTime.SpecifyKind(utcAhora, DateTimeKind.Utc));

    public override DateTimeOffset GetUtcNow() => _ahora;

    public void Avanzar(TimeSpan delta) => _ahora = _ahora.Add(delta);
}
