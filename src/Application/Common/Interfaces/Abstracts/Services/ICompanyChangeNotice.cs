namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>Tells the platform's SuperAdmins when a company changes how it is named and reached (its branches, its sign-in and receipt details).</summary>
public interface ICompanyChangeNotice
{
    /// <summary>The details as they are now, to be compared after the change.</summary>
    Task<IReadOnlyDictionary<string, string>> ReadAsync(int companyId, CancellationToken cancellationToken);

    /// <summary>Sends a notice naming what differs from <paramref name="before"/>; nothing when nothing does. Never throws.</summary>
    Task ReportAsync(int companyId, IReadOnlyDictionary<string, string> before, CancellationToken cancellationToken);
}
