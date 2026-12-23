namespace Application.UserCodes.Dtos.Response;

/// <summary>Null code: it was set before codes could be shown, or the account has none.</summary>
public sealed record UserCodeResponse(string? Code);
