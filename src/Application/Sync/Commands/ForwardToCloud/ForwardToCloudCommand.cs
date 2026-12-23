using Application.Sync.Dtos.Request;
using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Commands.ForwardToCloud;

/// <summary>Restaurant's server: does a change of the cloud's data in the cloud and fetches the result.</summary>
public record ForwardToCloudCommand(ForwardedRequest Request, int CompanyId) : IRequest<ForwardedResponse>;
