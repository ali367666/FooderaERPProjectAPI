namespace Application.EmployeeLeaves.Dtos.Request;

public class SaveEmployeeLeaveRequest
{
    public int EmployeeId { get; set; }
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public string? Note { get; set; }
}
