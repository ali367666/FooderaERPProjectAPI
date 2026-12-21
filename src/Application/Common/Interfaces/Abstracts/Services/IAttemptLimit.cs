namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>Too many wrong tries from one computer lock it out for a while.</summary>
public interface IAttemptLimit
{
    /// <summary>Counts an attempt before it is checked, so many sent at once cannot slip through. Not null: locked for this long.</summary>
    TimeSpan? TryBegin(string? ipAddress);

    /// <summary>How long the computer is locked for; null when it is not.</summary>
    TimeSpan? LockedFor(string? ipAddress);

    /// <summary>A right one forgets the wrong ones before it.</summary>
    void Succeeded(string? ipAddress);
}
