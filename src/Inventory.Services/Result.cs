namespace Inventory.Services;

public enum ResultStatus
{
    Success,
    NotFound,
    Conflict,
    Invalid
}

public record Result(ResultStatus Status, string? Error = null)
{
    public bool Succeeded => Status == ResultStatus.Success;

    public static Result Ok() => new(ResultStatus.Success);
    public static Result NotFound(string error) => new(ResultStatus.NotFound, error);
    public static Result Conflict(string error) => new(ResultStatus.Conflict, error);
    public static Result Invalid(string error) => new(ResultStatus.Invalid, error);
}

public sealed record Result<T>(ResultStatus Status, T? Value = default, string? Error = null) : Result(Status, Error)
{
    public static Result<T> Ok(T value) => new(ResultStatus.Success, value);
    public static implicit operator Result<T>(T value) => Ok(value);
    public static Result<T> Fail(Result failure) => new(failure.Status, default, failure.Error);
}
