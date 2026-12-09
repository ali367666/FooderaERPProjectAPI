namespace Application.Common.Interfaces;

/// <summary>The address this API is reachable at from outside — used for links put into e-mails.</summary>
public interface IPublicUrlProvider
{
    /// <summary>Base address without a trailing slash, e.g. "https://api.example.com".</summary>
    string ApiBaseUrl { get; }
}
