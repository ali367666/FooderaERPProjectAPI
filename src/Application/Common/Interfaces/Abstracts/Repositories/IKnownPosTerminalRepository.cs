namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface IKnownPosTerminalRepository
{
    /// <summary>Has this device signed in to the company recently?</summary>
    Task<bool> IsKnownAsync(int companyId, string terminalId, CancellationToken cancellationToken);

    /// <summary>Records a right sign-in from the device.</summary>
    Task RememberAsync(int companyId, string terminalId, int userId, CancellationToken cancellationToken);
}
