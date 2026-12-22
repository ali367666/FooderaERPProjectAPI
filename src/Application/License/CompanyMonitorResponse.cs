namespace Application.License;

/// <summary>A POS terminal of a company, for which a monitor key can be made.</summary>
public class CompanyMonitorResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = default!;
    public string? BranchName { get; set; }
}
