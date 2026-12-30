using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Services;
using Domain.Constants;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Services;

public class CompanyChangeNotice : ICompanyChangeNotice
{
    public const string NotificationType = "CompanyChange";

    private readonly AppDbContext _context;
    private readonly INotificationService _notifications;
    private readonly ILogger<CompanyChangeNotice> _logger;

    public CompanyChangeNotice(AppDbContext context, INotificationService notifications, ILogger<CompanyChangeNotice> logger)
    {
        _context = context;
        _notifications = notifications;
        _logger = logger;
    }

    public async Task<IReadOnlyDictionary<string, string>> ReadAsync(int companyId, CancellationToken cancellationToken)
    {
        var values = new Dictionary<string, string>();
        var branches = await _context.Restaurants.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.CompanyId == companyId)
            .ToListAsync(cancellationToken);
        foreach (var b in branches)
        {
            var name = $"\"{b.Name}\" filialı";
            values[$"b{b.Id}:ad"] = b.Name;
            values[$"b{b.Id}:ünvan"] = b.Address ?? "";
            values[$"b{b.Id}:telefon"] = b.Phone ?? "";
            values[$"b{b.Id}:e-poçt"] = b.Email ?? "";
            values[$"b{b.Id}:aktivlik"] = b.IsActive ? "aktiv" : "passiv";
            values[$"b{b.Id}:baş ofis"] = b.IsHeadOffice ? "bəli" : "xeyr";
            values[$"b{b.Id}"] = name;
        }

        var settings = await _context.CompanySettings.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(x => x.CompanyId == companyId, cancellationToken);
        values["s:giriş adı"] = settings?.LoginDisplayName ?? "";
        values["s:sloqan"] = settings?.Slogan ?? "";
        values["s:əlaqə telefonu"] = settings?.ContactPhoneNumber ?? "";
        values["s:giriş loqosu"] = settings?.LoginLogoUrl ?? "";
        values["s:hesabat loqosu"] = settings?.ReportLogoUrl ?? "";
        values["s:ünvan (giriş ekranı)"] = settings?.LoginLocation ?? "";
        values["s:sosial şəbəkələr"] = settings?.SocialLinks ?? "";
        return values;
    }

    public async Task ReportAsync(int companyId, IReadOnlyDictionary<string, string> before, CancellationToken cancellationToken)
    {
        try
        {
            var after = await ReadAsync(companyId, cancellationToken);
            var changes = after
                .Where(x => x.Key.Contains(':') && before.GetValueOrDefault(x.Key, "") != x.Value)
                .GroupBy(x => x.Key[..x.Key.IndexOf(':')])
                .Select(g => (g.Key == "s" ? "Şirkət tənzimləmələri" : after[g.Key]) + ": " + string.Join(", ",
                    g.Select(x => $"{x.Key[(g.Key.Length + 1)..]} «{before.GetValueOrDefault(x.Key, "")}» → «{x.Value}»")))
                .ToList();
            if (changes.Count == 0)
                return;

            var company = await _context.Companies.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.Id == companyId)
                .Select(x => new { x.Name, x.CompanyCode })
                .FirstOrDefaultAsync(cancellationToken);
            var message = $"{company?.Name} (biznes kodu: {company?.CompanyCode}). {string.Join("; ", changes)}.";
            if (message.Length > 900)
                message = message[..900] + "…";

            var superAdmins = await (from ur in _context.UserRoles
                                     join r in _context.Roles on ur.RoleId equals r.Id
                                     join u in _context.Users on ur.UserId equals u.Id
                                     where r.NormalizedName == AppRoles.SuperAdmin.ToUpper() && u.IsActive
                                     select new { u.Id, u.CompanyId })
                .Distinct()
                .ToListAsync(cancellationToken);
            foreach (var admin in superAdmins)
                await _notifications.CreateAsync(admin.Id, admin.CompanyId, "Şirkət məlumatı dəyişdirildi",
                    message, NotificationType, companyId, "Company", cancellationToken: cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "The notice about company {CompanyId}'s changed details could not be delivered.", companyId);
        }
    }
}
