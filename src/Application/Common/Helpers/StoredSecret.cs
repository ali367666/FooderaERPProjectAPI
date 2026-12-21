namespace Application.Common.Helpers;

/// <summary>How a value that was turned into a hash is told apart from one still stored as typed.</summary>
public static class StoredSecret
{
    public const string Prefix = "h1:";

    public static bool IsHashed(string value) => value.StartsWith(Prefix, StringComparison.Ordinal);
}
