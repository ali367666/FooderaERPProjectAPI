namespace Application.Workstation.Dtos.Request;

public class CreateWorkstationRequest
{
    /// <summary>Only the SuperAdmin may name the company; for everyone else the company comes from the token.</summary>
    public int? CompanyId { get; set; }
    public int? RestaurantId { get; set; }
    public string Name { get; set; } = default!;
    public bool IsActive { get; set; } = true;
}
