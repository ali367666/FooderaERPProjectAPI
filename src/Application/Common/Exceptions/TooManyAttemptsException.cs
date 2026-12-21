namespace Application.Common.Exceptions;

public class TooManyAttemptsException : Exception
{
    public TooManyAttemptsException(TimeSpan retryAfter)
        : base($"Çox sayda səhv cəhd. {(int)Math.Ceiling(retryAfter.TotalMinutes)} dəqiqə sonra yenidən cəhd edin.")
    {
        RetryAfter = retryAfter;
    }

    public TimeSpan RetryAfter { get; }
}
