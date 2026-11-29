namespace Application.Finance.Dtos;

public class FinanceDayDto
{
    public DateTime Date { get; set; }
    public decimal Income { get; set; }
    public decimal Expense { get; set; }
    public decimal Profit { get; set; }
    public List<FinanceLineDto> IncomeLines { get; set; } = new();
    public List<FinanceLineDto> ExpenseLines { get; set; } = new();
}
