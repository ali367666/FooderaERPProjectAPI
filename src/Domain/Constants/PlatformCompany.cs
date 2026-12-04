namespace Domain.Constants;

/// <summary>
/// The company the platform SuperAdmin account is attached to (its user needs a company). It is our own
/// seat, not a customer: it never appears among the companies and nothing can be changed or deleted on it.
/// </summary>
public static class PlatformCompany
{
    public const string Code = "FOODERA001";

    public const string Message = "Bu, platformanın öz şirkətidir — onun üzərində əməliyyat aparmaq olmaz.";
}
