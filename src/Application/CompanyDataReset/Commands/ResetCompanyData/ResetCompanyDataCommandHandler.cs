using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.CompanyDataReset.Dtos.Response;
using MediatR;

namespace Application.CompanyDataReset.Commands.ResetCompanyData;

public class ResetCompanyDataCommandHandler : IRequestHandler<ResetCompanyDataCommand, List<CompanyDataCountResponse>>
{
    private readonly ICompanyDataResetRepository _repository;
    private readonly ICurrentUserService _currentUser;

    private readonly ICompanyPurgeRepository _purge;
    private readonly IIdentityAdminService _identity;
    private readonly ICompanyDefaultsSeeder _defaults;
    private readonly IRestaurantRepository _restaurants;

    public ResetCompanyDataCommandHandler(
        ICompanyDataResetRepository repository, ICurrentUserService currentUser, ICompanyPurgeRepository purge,
        IIdentityAdminService identity, ICompanyDefaultsSeeder defaults, IRestaurantRepository restaurants)
    {
        _purge = purge;
        _identity = identity;
        _defaults = defaults;
        _restaurants = restaurants;
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<List<CompanyDataCountResponse>> Handle(ResetCompanyDataCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var name = await CompanyDataAccess.RequireCompanyAsync(_repository, _currentUser, request.CompanyId, ct);
        if (!string.Equals(request.ConfirmName.Trim(), name.Trim(), StringComparison.Ordinal))
            throw new BadRequestException("Yazdığınız ad şirkətin adı ilə eyni deyil.");

        if (request.Full)
            return await ResetToNewAsync(request.CompanyId, name, ct);

        if (request.Catalogs && !request.Operations
            && (await _repository.CountOperationsAsync(request.CompanyId, ct)).Any(x => x.Count > 0))
            throw new BadRequestException("Soraqçaları silmək üçün əməliyyatlar da silinməlidir — onlar soraqçalara bağlıdır.");

        return await _repository.ResetAsync(request.CompanyId, request.Operations, request.Catalogs, _currentUser.UserId, ct);
    }

    /// <summary>The company as a new one starts: its default roles, types and main branch, and nothing else.</summary>
    private async Task<List<CompanyDataCountResponse>> ResetToNewAsync(int companyId, string companyName, CancellationToken ct)
    {
        // Counted before: afterwards there is nothing left to count.
        var removed = (await _repository.CountOperationsAsync(companyId, ct))
            .Concat(await _repository.CountCatalogsAsync(companyId, ct))
            .Where(x => x.Count > 0)
            .ToList();

        await _purge.ResetToNewAsync(companyId, _currentUser.UserId, ct);

        await _identity.CloneDefaultRolesForCompanyAsync(companyId, ct);
        await _defaults.EnsureDefaultsAsync(companyId, ct);
        if (!await _restaurants.ExistsAsync(x => x.CompanyId == companyId && x.IsHeadOffice, ct))
        {
            await _restaurants.AddAsync(new Domain.Entities.Restaurant { Name = companyName, CompanyId = companyId, IsHeadOffice = true }, ct);
            await _restaurants.SaveChangesAsync(ct);
        }

        if (_currentUser.UserId is { } userId)
            await _identity.EnsureCompanyAdminRoleAsync(companyId, userId, ct);

        return removed;
    }
}
