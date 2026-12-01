namespace Application.Common.Interfaces.Abstracts.Services;

public interface IScaleReader
{
    /// <summary>
    /// Sends the command (if any) and returns what the scale answered, as soon as <c>isComplete</c> says there is
    /// enough, or after a few seconds. Throws a bad request when the scale cannot be reached.
    /// </summary>
    Task<string> ReadAsync(
        string host, int port, string? command, Func<string, bool> isComplete, CancellationToken ct);
}
