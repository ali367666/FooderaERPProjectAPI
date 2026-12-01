using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Stock.Commands.UpdateStoreSettings;

public record UpdateStoreSettingsCommand(StoreSettingsResponse Request) : IRequest<StoreSettingsResponse>;
