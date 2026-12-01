namespace Application.EmployeeLeaves.Dtos.Response;

public record EmployeeLeaveResponse(int Id, int EmployeeId, string EmployeeName, DateTime FromDate, DateTime ToDate, string? Note);
