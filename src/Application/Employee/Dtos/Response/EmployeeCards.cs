namespace Application.Employees.Dtos.Response;

/// <param name="OnShift">Null: the system does not record which employee is at work.</param>
public record EmployeeCards(int Total, int Active, int? OnShift, int OnLeave);
