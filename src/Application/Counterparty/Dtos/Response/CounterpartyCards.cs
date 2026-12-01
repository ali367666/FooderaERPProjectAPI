namespace Application.Counterparty.Dtos.Response;

/// <param name="Suppliers">Counterparties of the supplier categories.</param>
public record CounterpartyCards(int Total, int Active, int Suppliers, int Banks, decimal TotalDebtAzn);
