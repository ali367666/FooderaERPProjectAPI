namespace Application.WarehouseStock.Dtos.Response;

public record WarehouseDocumentCards(int Total, int Approved, int Draft, decimal ReceivedQuantity, int ReceivedProductCount);
