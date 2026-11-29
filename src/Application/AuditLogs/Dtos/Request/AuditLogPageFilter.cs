namespace Application.AuditLogs.Dtos.Request;

/// <summary>The column filters of the audit page. Text filters mean "contains".</summary>
public class AuditLogPageFilter
{
    public string? Id { get; set; }
    public string? User { get; set; }
    public string? ActionType { get; set; }
    public string? EntityName { get; set; }
    public string? EntityId { get; set; }
    public int? UserId { get; set; }
    public DateTime? FromUtc { get; set; }
    public DateTime? ToUtc { get; set; }
    public string? Search { get; set; }
    public int? CompanyId { get; set; }
    public bool OldestFirst { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
}
