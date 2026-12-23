namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>Five wrong admin panel sign-ins from one computer lock its sign-in for ten minutes.</summary>
public interface ILoginThrottle : IAttemptLimit
{
}
