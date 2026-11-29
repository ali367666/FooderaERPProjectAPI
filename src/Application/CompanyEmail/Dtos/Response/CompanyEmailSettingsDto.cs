namespace Application.CompanyEmail.Dtos.Response;

public class CompanyEmailSettingsDto
{
    public bool IsConfigured { get; set; }
    public string? Email { get; set; }
    public string? SenderName { get; set; }
}
