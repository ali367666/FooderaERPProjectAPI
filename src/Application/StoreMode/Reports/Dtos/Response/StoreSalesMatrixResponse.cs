namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreSalesMatrixResponse
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public List<string> GroupBy { get; set; } = new();
    public StoreSalesMatrixNode Total { get; set; } = new();
}
