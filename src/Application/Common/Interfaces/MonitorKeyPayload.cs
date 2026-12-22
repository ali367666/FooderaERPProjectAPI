namespace Application.Common.Interfaces;

/// <summary>
/// A signed key for one monitor of a restaurant: one computer registers with it. It carries no end date of its own —
/// all monitors of a company work as long as the company's licence key does. It must be entered before
/// <see cref="RedeemByUtc"/>; once entered, the computer stays registered. A key made for a POS terminal also carries
/// that terminal's name and branch: names, because the ids of the platform and of the restaurant's server may differ.
/// </summary>
public sealed record MonitorKeyPayload(string CompanyCode, string KeyId, DateTime RedeemByUtc, DateTime IssuedAtUtc,
    string? MonitorName = null, string? BranchName = null);
