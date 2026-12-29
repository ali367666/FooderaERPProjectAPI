using Domain.Common;

namespace Domain.Entities.Sync;

/// <summary>
/// Cloud: a company's data was reset. A restaurant's server that has not applied the newest mark clears its own records before
/// it sends or takes anything more.
/// </summary>
public class DataResetMark : BaseEntity<int>
{
    public int CompanyId { get; set; }
    /// <summary>The catalogs went too.</summary>
    public bool Catalogs { get; set; }
    /// <summary>The company was put back to how a new one starts.</summary>
    public bool Full { get; set; }
}
