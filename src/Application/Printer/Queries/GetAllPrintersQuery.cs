using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Printer.Commands;
using Application.Printer.Dtos;
using MediatR;

namespace Application.Printer.Queries;

public record GetAllPrintersQuery(int RestaurantId) : IRequest<List<PrinterResponse>> , Application.Common.Caching.ICachedQuery
{
    public string CacheKey => RestaurantId.ToString();

    // Dropped the moment any of these is saved; the duration is only a safety net.
    public TimeSpan CacheDuration => TimeSpan.FromMinutes(10);

    public IReadOnlyCollection<string> CacheTags => new[]
    {
        nameof(Domain.Entities.Printer),
        nameof(Domain.Entities.PrinterStationType),
    };
}
