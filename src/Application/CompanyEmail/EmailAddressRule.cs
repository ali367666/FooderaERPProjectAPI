using System.Net.Mail;
using Application.Common.Exceptions;

namespace Application.CompanyEmail;

public static class EmailAddressRule
{
    /// <summary>The trimmed address; throws when it is not a single plain e-mail address.</summary>
    public static string Require(string? value)
    {
        var address = value?.Trim() ?? string.Empty;
        if (address.Length is 0 or > 256 || !MailAddress.TryCreate(address, out var parsed) || parsed.Address != address)
            throw new BadRequestException("E-poçt ünvanı yanlışdır.");
        return address;
    }
}
