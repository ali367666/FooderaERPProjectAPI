using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Extras.Commands.ResumeStoreHeldSale;

/// <summary>Takes a held basket back: returns it and removes it from the held list.</summary>
public record ResumeStoreHeldSaleCommand(int Id) : IRequest<StoreHeldSaleResponse>;
