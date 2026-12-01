using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Stock.Queries.GetStoreSettings;

public record GetStoreSettingsQuery : IRequest<StoreSettingsResponse>;
