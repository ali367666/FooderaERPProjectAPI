using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.CompanyEmail.Dtos.Response;
using AutoMapper;
using Domain.Entities;
using MediatR;

namespace Application.CompanyEmail.Commands.SaveCompanyEmailSettings;

public class SaveCompanyEmailSettingsCommandHandler : IRequestHandler<SaveCompanyEmailSettingsCommand, CompanyEmailSettingsDto>
{
    private readonly ICompanyEmailSettingsRepository _repository;
    private readonly ICompanyEmailService _mail;
    private readonly IMapper _mapper;
    private readonly ICurrentUserService _currentUser;

    public SaveCompanyEmailSettingsCommandHandler(
        ICompanyEmailSettingsRepository repository, ICompanyEmailService mail, IMapper mapper, ICurrentUserService currentUser)
    {
        _repository = repository;
        _mail = mail;
        _mapper = mapper;
        _currentUser = currentUser;
    }

    public async Task<CompanyEmailSettingsDto> Handle(SaveCompanyEmailSettingsCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var request = command.Request;
        var email = EmailAddressRule.Require(request.Email);
        var senderName = request.SenderName?.Replace("\r", " ").Replace("\n", " ").Trim();
        if (senderName?.Length > 100)
            throw new BadRequestException("Göndərən adı 100 simvoldan çox ola bilməz.");
        // Google shows the App Password in groups of four; the spaces are not part of it.
        var password = new string((request.AppPassword ?? string.Empty).Where(c => !char.IsWhiteSpace(c)).ToArray());
        if (password.Length > 100)
            throw new BadRequestException("App Password çox uzundur.");

        var settings = await _repository.GetByCompanyIdAsync(companyId, ct);
        if (password.Length == 0 && (settings is null || !string.Equals(settings.Email, email, StringComparison.OrdinalIgnoreCase)))
            throw new BadRequestException("Bu ünvan üçün App Password yazın.");

        if (settings is null)
        {
            settings = new CompanyEmailSettings { CompanyId = companyId };
            await _repository.AddAsync(settings, ct);
        }

        settings.Email = email;
        settings.SenderName = string.IsNullOrEmpty(senderName) ? null : senderName;
        if (password.Length > 0)
            settings.ProtectedPassword = _mail.Protect(password);

        await _repository.SaveChangesAsync(ct);
        return _mapper.Map<CompanyEmailSettingsDto>(settings);
    }
}
