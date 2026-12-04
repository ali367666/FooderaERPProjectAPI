using Application.Company.Dtos.Responce;
using MediatR;

namespace Application.Company.Queries;

/// <summary>A suspended (archived) company is left out unless asked for — the companies screen asks for them to offer "restore".</summary>
public record GetCompaniesQuery(bool IncludeArchived = false) : IRequest<List<GetAllCompaniesResponse>>;
