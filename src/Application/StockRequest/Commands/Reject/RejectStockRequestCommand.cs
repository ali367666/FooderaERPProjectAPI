using Application.Common.Responce;
using MediatR;

namespace Application.StockRequests.Commands.Reject;

/// <param name="ByMailLink">Set by the server once the e-mail link's signature is checked; that stands in for a sign-in.</param>
public record RejectStockRequestCommand(int Id, bool ByMailLink = false) : IRequest<BaseResponse>;