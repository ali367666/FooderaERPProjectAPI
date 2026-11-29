namespace Application.StockRequests.Dtos.Response;

/// <param name="Approved">Approved and fulfilled.</param>
/// <param name="Pending">Submitted, waiting for a decision.</param>
public record StockRequestCards(int Total, int Approved, int Pending, int Rejected, int Draft);
