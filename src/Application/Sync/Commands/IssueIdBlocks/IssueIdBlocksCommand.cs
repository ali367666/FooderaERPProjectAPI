using Application.Sync.Dtos.Request;
using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Commands.IssueIdBlocks;

public record IssueIdBlocksCommand(string Token, IdBlocksRequest Request) : IRequest<List<IdBlockResponse>>;
