using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.PrinterStationType.Commands;
using Application.PrinterStationType.Dtos;
using MediatR;

namespace Application.PrinterStationType.Queries;

public record GetAllPrinterStationTypesQuery : IRequest<List<PrinterStationTypeResponse>> , Application.Common.Caching.ICachedQuery
{
    public string CacheKey => "all";

    // Dropped the moment any of these is saved; the duration is only a safety net.
    public TimeSpan CacheDuration => TimeSpan.FromMinutes(10);

    public IReadOnlyCollection<string> CacheTags => new[]
    {
        nameof(Domain.Entities.PrinterStationType),
    };
}
