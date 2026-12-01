namespace DersAsistani.Core.Results;

public enum ErrorType
{
    None,
    Validation,
    NotFound,
    Unauthorized,
    Forbidden,
    Conflict
}

/// <summary>
/// Business katmanının API'ye döndürdüğü standart sonuç. Beklenen hatalar (ör. "e-posta kayıtlı")
/// exception fırlatmak yerine bu tiple taşınır; API katmanı ErrorType'ı HTTP koduna çevirir.
/// </summary>
public class ServiceResult
{
    public bool IsSuccess { get; protected init; }
    public string? Error { get; protected init; }
    public ErrorType ErrorType { get; protected init; }

    public static ServiceResult Ok() => new() { IsSuccess = true };
    public static ServiceResult Fail(ErrorType type, string error) => new() { ErrorType = type, Error = error };
}

public class ServiceResult<T> : ServiceResult
{
    public T? Data { get; private init; }

    public static ServiceResult<T> Ok(T data) => new() { IsSuccess = true, Data = data };
    public new static ServiceResult<T> Fail(ErrorType type, string error) => new() { ErrorType = type, Error = error };
}
