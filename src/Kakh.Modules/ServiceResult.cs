namespace Kakh.Modules;

/// <summary>
/// نتیجه عملیات سرویس — الگوی Result بدون exceptions
/// </summary>
public class ServiceResult
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public string? ErrorCode { get; set; }

    public static ServiceResult Ok() => new() { Success = true };
    public static ServiceResult Fail(string error, string? code = null) => new() { Success = false, Error = error, ErrorCode = code };
}

public class ServiceResult<T> : ServiceResult
{
    public T? Data { get; set; }

    public static ServiceResult<T> Ok(T data) => new() { Success = true, Data = data };
    public static new ServiceResult<T> Fail(string error, string? code = null) => new() { Success = false, Error = error, ErrorCode = code };
}

/// <summary>
/// صفحه‌بندی نتایج لیست
/// </summary>
public class PagedResult<T>
{
    public IEnumerable<T> Items { get; set; } = Enumerable.Empty<T>();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}
