namespace Application.License;

public class IssuedMonitorKey
{
    public string Key { get; set; } = default!;
    public string? MonitorName { get; set; }
    public string? BranchName { get; set; }
}
