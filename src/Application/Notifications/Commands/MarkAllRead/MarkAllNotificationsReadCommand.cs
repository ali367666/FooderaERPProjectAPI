using Application.Common.Responce;
using MediatR;

namespace Application.Notifications.Commands.MarkAllRead;

public record MarkAllNotificationsReadCommand(int? CompanyId) : IRequest<BaseResponse<int>>;
