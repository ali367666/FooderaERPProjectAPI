namespace Application.Common.Interfaces;

/// <summary>
/// A signed key for one monitor of a restaurant: one computer registers with it. It carries no end date of its own —
/// all monitors of a company work as long as the company's licence key does. It must be entered before
/// <see cref="RedeemByUtc"/>; once entered, the computer stays registered.
/// </summary>
public sealed record MonitorKeyPayload(string CompanyCode, string KeyId, DateTime RedeemByUtc, DateTime IssuedAtUtc);
