using Domain.Common;

namespace Domain.Entities.StoreMode;

/// <summary>An item of expense (xərc maddəsi): salary, rent, utilities... A company keeps its own list.</summary>
public class StoreExpenseItem : CompanyEntity<int>
{
    public string Name { get; set; } = default!;
    public bool IsActive { get; set; } = true;
}
