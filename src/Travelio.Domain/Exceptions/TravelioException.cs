namespace Travelio.Domain.Exceptions;

public abstract class TravelioException : Exception
{
    public int StatusCode { get; }

    protected TravelioException(string message, int statusCode) : base(message)
    {
        StatusCode = statusCode;
    }
}

public sealed class DomainException : TravelioException
{
    public DomainException(string message) : base(message, 400) { }
}

public sealed class NotFoundException : TravelioException
{
    public NotFoundException(string entityName, object key)
        : base($"{entityName} ({key}) was not found.", 404) { }
}

public sealed class ForbiddenException : TravelioException
{
    public ForbiddenException(string message = "You do not have permission to perform this action.")
        : base(message, 403) { }
}

public sealed class ConflictException : TravelioException
{
    public ConflictException(string message) : base(message, 409) { }
}

public sealed class PaymentProviderUnavailableException : TravelioException
{
    public PaymentProviderUnavailableException()
        : base("Payment processing is not configured for this environment.", 503) { }
}

public sealed class AppValidationException : TravelioException
{
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public AppValidationException(IReadOnlyDictionary<string, string[]> errors)
        : base("One or more validation errors occurred.", 400)
    {
        Errors = errors;
    }
}
