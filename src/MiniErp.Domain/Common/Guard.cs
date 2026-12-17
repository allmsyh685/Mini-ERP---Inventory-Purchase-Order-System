using MiniErp.Domain.Exceptions;

namespace MiniErp.Domain.Common;

public static class Guard
{
    public static string AgainstNullOrWhiteSpace(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainValidationException($"{parameterName} is required.");
        }

        return value.Trim();
    }

    public static decimal AgainstNonPositive(decimal value, string parameterName)
    {
        if (value <= 0m)
        {
            throw new DomainValidationException($"{parameterName} must be greater than zero.");
        }

        return value;
    }

    public static decimal AgainstNegative(decimal value, string parameterName)
    {
        if (value < 0m)
        {
            throw new DomainValidationException($"{parameterName} cannot be negative.");
        }

        return value;
    }
}

