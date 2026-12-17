using FluentAssertions;
using MiniErp.Domain.Common;
using MiniErp.Domain.Exceptions;

namespace MiniErp.UnitTests;

public sealed class DomainGuardTests
{
    [Fact]
    public void AgainstNullOrWhiteSpace_Should_ReturnTrimmedValue_WhenValid()
    {
        var result = Guard.AgainstNullOrWhiteSpace("  MAT-001  ", "Code");

        result.Should().Be("MAT-001");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AgainstNullOrWhiteSpace_Should_ThrowDomainValidationException_WhenInvalid(string? input)
    {
        var action = () => Guard.AgainstNullOrWhiteSpace(input, "Code");

        action.Should()
            .Throw<DomainValidationException>()
            .WithMessage("*Code*");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AgainstNonPositive_Should_ThrowDomainValidationException_WhenZeroOrNegative(decimal value)
    {
        var action = () => Guard.AgainstNonPositive(value, "Quantity");

        action.Should()
            .Throw<DomainValidationException>()
            .WithMessage("*Quantity*");
    }

    [Fact]
    public void AgainstNegative_Should_AllowZeroAndPositive_AndThrowOnNegative()
    {
        Guard.AgainstNegative(0m, "Price").Should().Be(0m);
        Guard.AgainstNegative(12.5m, "Price").Should().Be(12.5m);

        var action = () => Guard.AgainstNegative(-0.01m, "Price");

        action.Should()
            .Throw<DomainValidationException>()
            .WithMessage("*Price*");
    }
}

