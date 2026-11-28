namespace AutoTechSeguridad.Negocio.DTOs;

/// <summary>
/// Resultado estándar de operaciones en la capa de negocio.
/// </summary>
public class OperacionResultado
{
    public bool Exitoso { get; init; }
    public string Mensaje { get; init; } = string.Empty;
    public string? CodigoError { get; init; }
    public IReadOnlyList<string> Errores { get; init; } = [];

    public static OperacionResultado Exito(string mensaje = "Operación completada correctamente.")
        => new() { Exitoso = true, Mensaje = mensaje };

    public static OperacionResultado Fallido(string mensaje, string? codigoError = null, IReadOnlyList<string>? errores = null)
        => new()
        {
            Exitoso = false,
            Mensaje = mensaje,
            CodigoError = codigoError,
            Errores = errores ?? [mensaje]
        };
}

public class OperacionResultado<T> : OperacionResultado
{
    public T? Datos { get; init; }

    public static OperacionResultado<T> Exito(T datos, string mensaje = "Operación completada correctamente.")
        => new() { Exitoso = true, Mensaje = mensaje, Datos = datos };

    public new static OperacionResultado<T> Fallido(string mensaje, string? codigoError = null, IReadOnlyList<string>? errores = null)
        => new()
        {
            Exitoso = false,
            Mensaje = mensaje,
            CodigoError = codigoError,
            Errores = errores ?? [mensaje]
        };
}
