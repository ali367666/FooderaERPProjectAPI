using Application.StoreMode.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace API;

public sealed class SignalRStoreRealtime : IStoreRealtime
{
    private readonly IHubContext<StoreHub> _hub;

    public SignalRStoreRealtime(IHubContext<StoreHub> hub)
    {
        _hub = hub;
    }

    public Task PublishAsync(int companyId, string eventName, object payload, CancellationToken ct)
        => _hub.Clients.Group(StoreHub.Group(companyId)).SendAsync(eventName, payload, ct);
}
