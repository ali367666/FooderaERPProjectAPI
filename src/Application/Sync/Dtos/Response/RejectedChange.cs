namespace Application.Sync.Dtos.Response;

public class RejectedChange
{
    public string Table { get; set; } = default!;
    public int Id { get; set; }
    public string Reason { get; set; } = default!;
}
