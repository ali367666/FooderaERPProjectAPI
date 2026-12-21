namespace Domain.Constants;

/// <summary>How one person's own grants and removals change what their roles give.</summary>
public static class UserPermissionRules
{
    /// <summary>
    /// Adds the grants (never beyond the ceiling the company can hold, when there is one), then removes the removals:
    /// a removal wins over a grant of the same permission.
    /// </summary>
    public static void Apply(
        ISet<string> effective,
        IEnumerable<string> granted,
        IEnumerable<string> revoked,
        IReadOnlySet<string>? ceiling)
    {
        foreach (var permission in granted)
        {
            if (ceiling is null || ceiling.Contains(permission))
                effective.Add(permission);
        }

        foreach (var permission in revoked)
            effective.Remove(permission);
    }
}
