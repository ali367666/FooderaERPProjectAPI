using Domain.Common;

namespace Domain.Entities;

/// <summary>
/// A POS device that has signed in with a right code. Wrong codes typed elsewhere never close its sign-in, also after the server restarts.
/// </summary>
public class KnownPosTerminal : CompanyEntity<int>
{
    /// <summary>The id the device made for itself and sends with every POS sign-in.</summary>
    public string TerminalId { get; set; } = default!;

    public DateTime LastSignInAtUtc { get; set; }
}
