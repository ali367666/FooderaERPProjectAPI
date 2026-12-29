namespace Application.Sync.Dtos.Response;

public class SnapshotResponse
{
    public int CompanyId { get; set; }

    /// <summary>The company's newest data reset, 0 when it never had one.</summary>
    public int ResetMarkId { get; set; }
    /// <summary>A reset the asking server has not acted on took the catalogs.</summary>
    public bool ResetCatalogs { get; set; }
    /// <summary>A reset the asking server has not acted on was a full one.</summary>
    public bool ResetFull { get; set; }

    /// <summary>Only the tables that changed.</summary>
    public List<SnapshotTableResponse> Tables { get; set; } = new();

    /// <summary>Only with <c>IncludeBranchData</c>: the branch's own rows, to be added once.</summary>
    public List<SnapshotTableResponse> BranchTables { get; set; } = new();
}
