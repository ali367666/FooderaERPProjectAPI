using Application.Common.Exceptions;
using Application.Fiscal;
using Domain.Enums;

namespace Application.FiscalDevice.Commands;

internal static class FiscalDeviceSettingsRule
{
    /// <summary>
    /// The settings to store. The server calls the address written in them, so only the SuperAdmin may set or
    /// change them; anyone else keeps what is saved.
    /// </summary>
    public static string? Resolve(bool isSuperAdmin, FiscalDeviceProvider provider, string? sent, string? saved)
    {
        var value = string.IsNullOrWhiteSpace(sent) ? null : sent.Trim();

        if (!isSuperAdmin)
        {
            if (value is not null && value != saved)
                throw new BadRequestException("Veb cihaz ayarlarını yalnız SuperAdmin dəyişə bilər.");
            return saved;
        }

        value ??= saved;
        if (provider == FiscalDeviceProvider.CustomHttp)
        {
            var (_, error) = HttpFiscalProfileReader.Read(value);
            if (error is not null)
                throw new BadRequestException(error);
        }

        return value;
    }
}
