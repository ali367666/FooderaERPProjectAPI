namespace Application.PlatformContacts.Dtos.Request;

public class SavePlatformContactRequest
{
    public string Name { get; set; } = string.Empty;
    public string? LogoUrl { get; set; }
    public string? Phone { get; set; }
    public string? SecondPhone { get; set; }
    public string? WhatsApp { get; set; }
    public string? Email { get; set; }
    public string? Website { get; set; }
    public string? Address { get; set; }
    public string? WorkHours { get; set; }
}
