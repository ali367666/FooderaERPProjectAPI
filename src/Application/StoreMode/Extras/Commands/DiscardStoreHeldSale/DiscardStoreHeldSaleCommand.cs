using MediatR;

namespace Application.StoreMode.Extras.Commands.DiscardStoreHeldSale;

public record DiscardStoreHeldSaleCommand(int Id) : IRequest<bool>;
