namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>Five wrong admin panel sign-ins from one computer lock its sign-in for an hour.</summary>
public interface ILoginThrottle : IAttemptLimit
{
}
