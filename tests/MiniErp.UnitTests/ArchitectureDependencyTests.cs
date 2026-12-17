using FluentAssertions;
using MiniErp.Application;
using MiniErp.Domain.Exceptions;

namespace MiniErp.UnitTests;

public sealed class ArchitectureDependencyTests
{
    private static readonly string[] ForbiddenDomainPrefixes =
    [
        "MiniErp.",
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "Npgsql",
        "Serilog",
        "Swashbuckle",
        "FluentValidation"
    ];

    [Fact]
    public void Domain_Should_Not_Reference_Other_Projects_Or_External_Frameworks()
    {
        var referencedAssemblies = typeof(DomainException)
            .Assembly
            .GetReferencedAssemblies()
            .Select(assemblyName => assemblyName.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Cast<string>()
            .ToArray();

        referencedAssemblies
            .Where(name => ForbiddenDomainPrefixes.Any(prefix =>
                name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            .Should()
            .BeEmpty("MiniErp.Domain must remain completely independent of outer layers and frameworks.");
    }

    [Fact]
    public void Application_Should_Not_Reference_Infrastructure_Or_Api()
    {
        var referencedAssemblies = typeof(DependencyInjection)
            .Assembly
            .GetReferencedAssemblies()
            .Select(assemblyName => assemblyName.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Cast<string>()
            .ToArray();

        referencedAssemblies
            .Should()
            .NotContain("MiniErp.Infrastructure")
            .And.NotContain("MiniErp.Api");

        referencedAssemblies
            .Where(name =>
                name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Npgsql", StringComparison.OrdinalIgnoreCase))
            .Should()
            .BeEmpty("MiniErp.Application must not depend directly on EF Core or Npgsql.");
    }
}

