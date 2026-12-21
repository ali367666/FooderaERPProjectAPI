namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>Three wrong registration or licence keys from one computer lock its entry for an hour.</summary>
public interface IRegistrationThrottle : IAttemptLimit
{
}
