using System.Security.Claims;
using API.Sync;
using Application.Common.Exceptions;
using Application.Sync.Queries.GetBranchActingUser;
using Infrastructure.Sync;
using MediatR;

namespace API.Middlewares;

/// <summary>
/// Cloud: a change passed on by a restaurant's server is done in the name of the person who asked for it there,
/// with that account's permissions as the cloud has them. Only changes of the cloud's data are taken this way.
/// </summary>
public class BranchActingUserMiddleware
{
    /// <summary>Set for such a request: its computer was checked by the restaurant's server.</summary>
    public const string ActingItem = "BranchActing";

    private readonly RequestDelegate _next;

    public BranchActingUserMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IMediator mediator)
    {
        if (!context.Request.Headers.TryGetValue(CloudSyncClient.UserHeader, out var user))
        {
            await _next(context);
            return;
        }

        if (!CloudDataActions.IsChange(context) || CloudDataActions.Of(context) is not { } action
            || !CloudDataActions.CanBeForwarded(action))
            throw new BadRequestException("Bu əməliyyat restoran serverindən edilmir.");

        var claims = await mediator.Send(new GetBranchActingUserQuery(
            context.Request.Headers[CloudSyncClient.TokenHeader].ToString(),
            int.TryParse(user, out var id) ? id : 0,
            context.Request.Headers[CloudSyncClient.SchemaHeader].ToString()));

        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Branch"));
        context.Items[ActingItem] = true;
        await _next(context);
    }
}
