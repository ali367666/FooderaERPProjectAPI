using Domain.Common;

namespace Domain.Entities;

public class CounterpartyCategory : CompanyEntity<int>, Domain.Common.ISoftDeletable
{
    public bool IsDeleted { get; set; }

    public string Name { get; set; } = default!;
    public bool IsActive { get; set; } = true;
}
