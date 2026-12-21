using Domain.Common;

namespace Domain.Entities.Sync;

/// <summary>Cloud: a range of ids of one table given to one branch server. The cloud never uses those ids itself.</summary>
public class SyncIdBlock : BaseEntity<int>
{
    public int BranchServerId { get; set; }
    public BranchServer BranchServer { get; set; } = default!;
    public string TableName { get; set; } = default!;
    public int FirstId { get; set; }
    public int LastId { get; set; }
}
