namespace Application.Common.Exceptions;

/// <summary>A restaurant's server could not reach the cloud at all: nothing was done there.</summary>
public class CloudUnreachableException : BadRequestException
{
    public CloudUnreachableException(string message) : base(message)
    {
    }
}
