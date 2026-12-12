namespace Application.Common.Caching;

public static class CacheTag
{
    /// <summary>Every cached answer of a company depends on this tag; it is dropped when the company's data is changed in bulk.</summary>
    public const string CompanyWide = "*";
}
