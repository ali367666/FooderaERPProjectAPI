using Application.Common.Responce;
using MediatR;

namespace Application.Company.Commands.SetArchived;

/// <summary>Suspends a company (nobody of it can sign in; its data stays) or restores it. Only the platform SuperAdmin may do it.</summary>
public record SetCompanyArchivedCommand(int CompanyId, bool Archived) : IRequest<BaseResponse>;
