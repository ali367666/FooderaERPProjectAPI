namespace Application.Common.Responce;

/// <summary>One page of a list, with the total so the screen can show "1–25 of 4 312" and the page buttons.</summary>
public class PagedResponse<T>
{
    public List<T> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}
