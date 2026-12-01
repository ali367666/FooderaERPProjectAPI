using Application.StoreMode.Approvals.Dtos.Request;
using Application.StoreMode.Approvals.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Approvals.Commands.CheckStoreApproval;

/// <summary>
/// Asks the server whether a step that only changes the cart on the screen is allowed. A cashier without the permission
/// needs a manager's username and password; the approval is logged. Nothing is changed besides that log entry.
/// </summary>
public record CheckStoreApprovalCommand(CheckStoreApprovalRequest Request) : IRequest<CheckStoreApprovalResponse>;
