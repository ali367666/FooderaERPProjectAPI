using Application.Finance.Dtos.Request;
using Application.Finance.Dtos;
using MediatR;

namespace Application.Finance.Queries.GetFinanceEntries;

public record GetFinanceEntriesQuery(GetFinanceEntriesRequest Request) : IRequest<List<FinanceEntryResponse>>;
