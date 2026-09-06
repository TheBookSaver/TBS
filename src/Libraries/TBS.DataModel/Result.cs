namespace TBS.DataModel;

/// <summary>
/// Explicit result type for pipeline operations.
/// Avoids exception-driven flow in feed parsing, correlation, filter pipeline.
/// </summary>
public sealed record Result<T>
{
    public T?     Value     { get; init; }
    public string? Error    { get; init; }
    public bool   IsSuccess { get; init; }

    public static Result<T> Ok(T value)       => new() { Value = value, IsSuccess = true };
    public static Result<T> Fail(string error) => new() { Error = error, IsSuccess = false };

    public Result<TOut> Map<TOut>(Func<T, TOut> mapper) =>
        IsSuccess ? Result<TOut>.Ok(mapper(Value!)) : Result<TOut>.Fail(Error!);

    public override string ToString() =>
        IsSuccess ? $"Ok({Value})" : $"Fail({Error})";
}