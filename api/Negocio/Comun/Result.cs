namespace ArqApp.Negocio.Comun;

public readonly record struct Unit
{
    public static Unit Value => default;
}

/// Resultado de un caso de uso: los errores de negocio viajan aquí, no como excepciones.
public sealed record Result<T>(T? Value, int Status, string? Error = null, object? Detalle = null)
{
    public bool IsSuccess => Status < 300;

    public static Result<T> Success(T value) => new(value, 200);
    public static Result<T> Failure(string error, object? detalle = null) => new(default, 400, error, detalle);
    public static Result<T> NotFound(string error) => new(default, 404, error);
    public static Result<T> Forbidden(string error) => new(default, 403, error);
    public static Result<T> Conflict(string error, object? detalle = null) => new(default, 409, error, detalle);
    public static Result<T> Invalid(string error, object? detalle = null) => new(default, 422, error, detalle);

    /// Propaga un error a otro tipo de resultado.
    public Result<U> Como<U>() => new(default, Status, Error, Detalle);
}

public static class ResultHttp
{
    public static IResult ToHttp<T>(this Result<T> r, Func<T, IResult> ok) =>
        r.IsSuccess
            ? ok(r.Value!)
            : TypedResults.Problem(detail: r.Error, statusCode: r.Status,
                extensions: r.Detalle is null ? null : new Dictionary<string, object?> { ["detalle"] = r.Detalle });

    public static IResult ToHttp<T>(this Result<T> r) =>
        r.ToHttp(v => v is Unit ? TypedResults.NoContent() : TypedResults.Ok(v));
}
