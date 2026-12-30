using System.Text.Json;
using API.Sync;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Sync.Commands.ForwardToCloud;
using Application.Sync.Commands.SetDishPrinters;
using Application.Sync.Dtos.Request;
using Application.Sync.Queries.GetSyncStatus;
using Infrastructure.Services;
using MediatR;

namespace API.Middlewares;

/// <summary>
/// Restaurant's server connected to the cloud: a change of menu, staff, tables or settings is made in the cloud
/// and downloaded at once, because a change made only here would be overwritten by the next download. While the cloud
/// cannot be reached, the menu and the halls are changed here and sent up later.
/// </summary>
public class CloudForwardingMiddleware
{
    private const long MaxBodyBytes = 10_000_000;

    private readonly RequestDelegate _next;

    public CloudForwardingMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(
        HttpContext context,
        IMediator mediator,
        ICurrentUserService currentUser,
        ICloudDataGuard guard,
        ICloudFileMirror mirror,
        FileAddress files)
    {
        if (!CloudDataActions.IsChange(context) || context.User.Identity?.IsAuthenticated != true
            || CloudDataActions.Of(context) is not { } action
            || !(CloudDataActions.CanBeForwarded(action) || CloudDataActions.IsCloudPanelOnly(action))
            || await mediator.Send(new GetSyncStatusQuery()) is not { IsLocal: true, IsConnected: true })
        {
            await _next(context);
            return;
        }

        if (CloudDataActions.IsCloudPanelOnly(action))
            throw new BadRequestException("Bu əməliyyat yalnız buluddakı paneldən edilir.");

        context.Request.EnableBuffering();
        var body = await ReadBodyAsync(context.Request);
        var isDish = action is { ControllerName: "MenuItems", ActionName: "Update" };
        var isUpload = action is { ControllerName: "Files", ActionName: "Upload" };

        Application.Sync.Dtos.Response.ForwardedResponse response;
        try
        {
            response = await mediator.Send(new ForwardToCloudCommand(new ForwardedRequest
            {
                Method = context.Request.Method,
                PathAndQuery = context.Request.Path + context.Request.QueryString.ToString(),
                ContentType = context.Request.ContentType,
                Body = body,
                UserId = currentUser.UserId
            }, currentUser.CompanyId), context.RequestAborted);
        }
        catch (CloudUnreachableException) when (CloudDataActions.WorksOffline(action) || isUpload)
        {
            // Without internet the menu and the halls are changed here and sent up later, and a file the restaurant
            // needs for its own records (a purchase, the cash book) is still kept.
            guard.OfflineEdit = CloudDataActions.WorksOffline(action);
            context.Request.Body.Position = 0;
            await _next(context);
            return;
        }

        if (response.IsSuccess && isDish)
            await KeepPrintersAsync(context, mediator, currentUser.CompanyId, body);

        context.Response.StatusCode = response.StatusCode;
        if (response.ContentType is not null)
            context.Response.ContentType = response.ContentType;
        var answer = response.IsSuccess && isUpload
            ? await WithLocalCopyAsync(response.Body, mirror, files, context.RequestAborted)
            : response.Body;
        if (answer.Length > 0)
            await context.Response.Body.WriteAsync(answer, context.RequestAborted);
    }

    private static async Task<byte[]> ReadBodyAsync(HttpRequest request)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, request.HttpContext.RequestAborted)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > MaxBodyBytes)
                throw new BadRequestException("Göndərilən fayl çox böyükdür.");
        }

        return buffer.ToArray();
    }

    private static async Task KeepPrintersAsync(HttpContext context, IMediator mediator, int companyId, byte[] body)
    {
        if (!int.TryParse(context.Request.RouteValues["id"]?.ToString(), out var id))
            return;

        using var document = JsonDocument.Parse(body);
        int? Read(string name) => document.RootElement.EnumerateObject()
            .Where(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind == JsonValueKind.Number)
            .Select(p => (int?)p.Value.GetInt32())
            .FirstOrDefault();

        await mediator.Send(new SetDishPrintersCommand(id, companyId, Read("printerId"), Read("setPrinterId")));
    }

    /// <summary>The picture is fetched here too, and shown under this server's address.</summary>
    private static async Task<byte[]> WithLocalCopyAsync(
        byte[] body, ICloudFileMirror mirror, FileAddress files, CancellationToken cancellationToken)
    {
        var json = System.Text.Json.Nodes.JsonNode.Parse(body);
        if (json?["data"]?["url"]?.GetValue<string>() is not { } url)
            return body;

        await mirror.DownloadMissingAsync(new[] { url }, cancellationToken);
        json["data"]!["url"] = files.Current(url);
        return JsonSerializer.SerializeToUtf8Bytes(json);
    }
}
