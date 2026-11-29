namespace Application.AuditLogs.Dtos.Response;

public class AuditLogPageResponse
{
    public List<AuditLogResponse> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}
