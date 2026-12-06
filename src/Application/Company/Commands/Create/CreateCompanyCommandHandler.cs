using Application.Common.Extensions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Common.Responce;
using Application.Company.Dtos.Responce;
using AutoMapper;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Company.Commands.Create;

public sealed class CreateCompanyCommandHandler
    : IRequestHandler<CreateCompanyCommand, BaseResponse<CreateCompanyResponse>>
{
    private readonly ICompanyRepository _repository;
    private readonly IRestaurantRepository _restaurantRepository;
    private readonly ICompanyDepositRepository _depositRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IAuditLogService _auditLogService;
    private readonly IIdentityAdminService _identityAdminService;
    private readonly ICompanyDefaultsSeeder _companyDefaultsSeeder;
    private readonly IMapper _mapper;
    private readonly ILogger<CreateCompanyCommandHandler> _logger;

    public CreateCompanyCommandHandler(
        ICompanyRepository repository,
        IRestaurantRepository restaurantRepository,
        ICompanyDepositRepository depositRepository,
        ICurrentUserService currentUserService,
        IAuditLogService auditLogService,
        IIdentityAdminService identityAdminService,
        ICompanyDefaultsSeeder companyDefaultsSeeder,
        IMapper mapper,
        ILogger<CreateCompanyCommandHandler> logger)
    {
        _repository = repository;
        _restaurantRepository = restaurantRepository;
        _depositRepository = depositRepository;
        _currentUserService = currentUserService;
        _auditLogService = auditLogService;
        _identityAdminService = identityAdminService;
        _companyDefaultsSeeder = companyDefaultsSeeder;
        _mapper = mapper;
        _logger = logger;
    }

    public async Task<BaseResponse<CreateCompanyResponse>> Handle(
        CreateCompanyCommand request,
        CancellationToken cancellationToken)
    {
        try
        {
            var dto = request.Request;

            _logger.LogInformation(
                "CreateCompanyCommand başladı. CompanyCode: {CompanyCode}, Name: {Name}",
                dto.CompanyCode,
                dto.Name);

            var companyCodeExists = await _repository.AnyAsync(
                x => x.CompanyCode == dto.CompanyCode,
                cancellationToken);

            if (companyCodeExists)
            {
                _logger.LogWarning(
                    "Company yaradılmadı. CompanyCode artıq mövcuddur. CompanyCode: {CompanyCode}",
                    dto.CompanyCode);

                return BaseResponse<CreateCompanyResponse>.Fail("Bu company code artıq mövcuddur.");
            }

            var companyNameExists = await _repository.AnyAsync(
                x => x.Name == dto.Name,
                cancellationToken);

            if (companyNameExists)
            {
                _logger.LogWarning(
                    "Company yaradılmadı. CompanyName artıq mövcuddur. Name: {Name}",
                    dto.Name);

                return BaseResponse<CreateCompanyResponse>.Fail("Bu company name artıq mövcuddur.");
            }

            if (!Enum.IsDefined(dto.Country))
            {
                _logger.LogWarning(
                    "Company yaradılmadı. Ölkə düzgün seçilməyib. Country: {Country}",
                    dto.Country);

                return BaseResponse<CreateCompanyResponse>.Fail("Ölkə düzgün seçilməyib.");
            }

            // The account belongs to the platform team and is signed in to with the company code, so its name is only an internal id.
            var ownerUserName = $"sa-{Guid.NewGuid():N}";
            var ownerEmail = $"{ownerUserName}@platform.local";

            var ownerError = await _identityAdminService.ValidateCompanySuperAdminAsync(
                ownerUserName, ownerEmail, dto.OwnerCode, cancellationToken);
            if (ownerError is not null)
                return BaseResponse<CreateCompanyResponse>.Fail(ownerError);

            var company = _mapper.Map<Domain.Entities.Company>(dto);
            company.CountryCode = dto.Country.GetCode();

            await _repository.AddAsync(company, cancellationToken);
            await _repository.SaveChangesAsync(cancellationToken);

            // The company's owner comes first: if it cannot be created the company is taken back, so there is
            // never a company nobody can sign in to (and the real reason is shown instead of a silent success).
            var (ownerOk, ownerCreateError) = await _identityAdminService.CreateCompanySuperAdminAsync(
                company.Id, "Platforma SuperAdmin", ownerUserName, ownerEmail, dto.OwnerCode, cancellationToken);
            if (!ownerOk)
            {
                _logger.LogError(
                    "Şirkət SuperAdmin-i yaradılmadı. CompanyId: {CompanyId}, Xəta: {Error}",
                    company.Id, ownerCreateError);
                _repository.Delete(company);
                await _repository.SaveChangesAsync(cancellationToken);
                return BaseResponse<CreateCompanyResponse>.Fail(
                    $"Şirkət SuperAdmin-i yaradıla bilmədi: {ownerCreateError}");
            }

            await _identityAdminService.CloneDefaultRolesForCompanyAsync(company.Id, cancellationToken);
            await _companyDefaultsSeeder.EnsureDefaultsAsync(company.Id, cancellationToken);

            // Tək-filiallı biznes üçün Filiallar səhifəsinə əlavə addım atmasın deyə, şirkətin adı
            // ilə eyni adda ilk filial avtomatik yaradılır — çox-filiallı olanlar sadəcə üstünə əlavə edir.
            await _restaurantRepository.AddAsync(
                new Domain.Entities.Restaurant { Name = company.Name, CompanyId = company.Id, IsHeadOffice = true },
                cancellationToken);
            await _restaurantRepository.SaveChangesAsync(cancellationToken);

            // The amount the company starts working with is kept as its opening deposit.
            if (dto.OpeningDepositAmount is > 0)
            {
                await _depositRepository.AddAsync(new Domain.Entities.CompanyDeposit
                {
                    CompanyId = company.Id,
                    Amount = Math.Round(dto.OpeningDepositAmount.Value, 2, MidpointRounding.AwayFromZero),
                    IsOpening = true,
                    Note = string.IsNullOrWhiteSpace(dto.OpeningDepositNote) ? null : dto.OpeningDepositNote.Trim(),
                    CreatedByUserId = _currentUserService.UserId,
                }, cancellationToken);
                await _depositRepository.SaveChangesAsync(cancellationToken);
            }

            await _auditLogService.LogAsync(
                new AuditLogEntry
                {
                    EntityName = "Company",
                    EntityId = company.Id.ToString(),
                    ActionType = "Create",
                    Message = $"Company yaradıldı. Id: {company.Id}, Code: {company.CompanyCode}, Ad: {company.Name}",
                    IsSuccess = true
                },
                cancellationToken);

            _logger.LogInformation(
                "Company uğurla yaradıldı. CompanyId: {CompanyId}, CompanyCode: {CompanyCode}, Name: {Name}",
                company.Id,
                company.CompanyCode,
                company.Name);

            var response = new CreateCompanyResponse
            {
                Id = company.Id,
                Message = "Şirkət uğurla yaradıldı"
            };

            return BaseResponse<CreateCompanyResponse>.Ok(response, "Şirkət uğurla yaradıldı");
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "CreateCompanyCommand zamanı xəta baş verdi. CompanyCode: {CompanyCode}, Name: {Name}",
                request.Request.CompanyCode,
                request.Request.Name);

            throw;
        }
    }
}