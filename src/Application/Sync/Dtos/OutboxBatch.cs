using Application.Sync.Dtos.Request;

namespace Application.Sync.Dtos;

/// <summary>What is about to be sent, and the outbox entries it covers.</summary>
public class OutboxBatch
{
    public List<long> EntryIds { get; set; } = new();
    public List<UploadChange> Changes { get; set; } = new();
}
