namespace Application.Common.Responce;

/// <summary>Keeps a requested page inside sane bounds, so a client cannot ask for page 0 or for a million rows at once.</summary>
public static class PageRequest
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 200;

    public static (int Page, int PageSize, int Skip) Normalize(int page, int pageSize)
    {
        var size = pageSize <= 0 ? DefaultPageSize : Math.Min(pageSize, MaxPageSize);
        var number = Math.Max(1, page);
        return (number, size, (number - 1) * size);
    }
}
