namespace Application.CompanyDataReset.Dtos.Response;

public class CompanyDataSummaryResponse
{
    public int CompanyId { get; set; }
    public string CompanyName { get; set; } = string.Empty;
    public List<CompanyDataCountResponse> Operations { get; set; } = new();
    public List<CompanyDataCountResponse> Catalogs { get; set; } = new();
}
