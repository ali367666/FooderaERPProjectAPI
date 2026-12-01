using System.Security.Cryptography;
using Application.Common.Exceptions;
using Application.Common.Interfaces.Abstracts.Services;
using Domain.Entities;
using Infrastructure.Options;
using Infrastructure.Persistence.Context;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Services;

public class CompanyEmailService : ICompanyEmailService
{
    // Companies send through Gmail only: a free host field would let a tenant point the server at any address of its network.
    private const string GmailHost = "smtp.gmail.com";
    private const int GmailPort = 587;

    private readonly AppDbContext _db;
    private readonly IDataProtector _protector;
    private readonly ILogger<CompanyEmailService> _logger;

    public CompanyEmailService(AppDbContext db, IDataProtectionProvider protection, ILogger<CompanyEmailService> logger)
    {
        _db = db;
        _protector = protection.CreateProtector("CompanyEmail.AppPassword.v1");
        _logger = logger;
    }

    public string Protect(string password) => _protector.Protect(password);

    public async Task SendTestAsync(int companyId, string to, CancellationToken cancellationToken)
    {
        var settings = await SmtpSettingsAsync(companyId, cancellationToken)
            ?? throw new BadRequestException("Əvvəlcə Gmail ayarlarını yadda saxlayın.");

        try
        {
            await SmtpMailer.SendAsync(
                settings, to, "Foodera ERP — test məktubu",
                "<p>Bu test məktubudur. Poçt ayarlarınız işləyir.</p>", cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Test məktubu göndərilmədi. CompanyId: {CompanyId}", companyId);
            throw new BadRequestException("Məktub göndərilmədi. Gmail ünvanını, App Password-u və internet bağlantısını yoxlayın.");
        }
    }

    /// <summary>The company's mail account ready for sending; null when it has none.</summary>
    internal async Task<EmailSettings?> SmtpSettingsAsync(int companyId, CancellationToken cancellationToken)
    {
        var row = await _db.CompanyEmailSettings.AsNoTracking()
            .FirstOrDefaultAsync(x => x.CompanyId == companyId, cancellationToken);
        if (row is null)
            return null;

        string password;
        try
        {
            password = _protector.Unprotect(row.ProtectedPassword);
        }
        catch (CryptographicException ex)
        {
            // The server's encryption keys changed (a new computer, a lost volume).
            _logger.LogError(ex, "Poçt parolu açılmadı. CompanyId: {CompanyId}", companyId);
            throw new BadRequestException("Saxlanmış poçt parolu oxunmadı. Tənzimləmələrdə App Password-u yenidən yazın.");
        }

        var name = row.SenderName
            ?? await _db.Companies.Where(c => c.Id == companyId).Select(c => c.Name).FirstOrDefaultAsync(cancellationToken)
            ?? row.Email;

        return new EmailSettings
        {
            Host = GmailHost,
            Port = GmailPort,
            UseSsl = false,
            UserName = row.Email,
            Password = password,
            FromEmail = row.Email,
            FromName = name
        };
    }
}
