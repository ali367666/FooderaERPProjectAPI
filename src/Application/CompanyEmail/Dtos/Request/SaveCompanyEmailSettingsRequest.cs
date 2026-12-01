namespace Application.CompanyEmail.Dtos.Request;

public class SaveCompanyEmailSettingsRequest
{
    public string Email { get; set; } = default!;
    public string? SenderName { get; set; }
    /// <summary>The Gmail App Password. Empty keeps the saved one (only while the address stays the same).</summary>
    public string? AppPassword { get; set; }
}
