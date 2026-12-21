namespace Application.Sync.Dtos.Response;

public class SnapshotResponse
{
    public int CompanyId { get; set; }

    /// <summary>Only the tables that changed.</summary>
    public List<SnapshotTableResponse> Tables { get; set; } = new();

    /// <summary>Only with <c>IncludeBranchData</c>: the branch's own rows, to be added once.</summary>
    public List<SnapshotTableResponse> BranchTables { get; set; } = new();
}
