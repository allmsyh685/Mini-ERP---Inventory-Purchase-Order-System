using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniErp.Domain.Exceptions;
using Npgsql;

namespace MiniErp.Api.Middleware;

public sealed class GlobalExceptionMiddleware
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly IHostEnvironment _environment;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger,
        IHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception)
        {
            await HandleExceptionAsync(context, exception);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var (statusCode, typeUri, title, detail, errors) = MapException(exception);

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(
                exception,
                "Unhandled exception while processing {Method} {Path} (CorrelationId: {CorrelationId})",
                context.Request.Method,
                context.Request.Path,
                context.TraceIdentifier);
        }
        else
        {
            _logger.LogWarning(
                "Request {Method} {Path} failed with {StatusCode}: {Message} (CorrelationId: {CorrelationId})",
                context.Request.Method,
                context.Request.Path,
                statusCode,
                exception.Message,
                context.TraceIdentifier);
        }

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";

        if (errors is not null)
        {
            var validationProblem = new ValidationProblemDetails(errors)
            {
                Type = typeUri,
                Status = statusCode,
                Title = title,
                Detail = detail,
                Instance = context.Request.Path
            };
            validationProblem.Extensions["traceId"] = context.TraceIdentifier;
            validationProblem.Extensions["correlationId"] = context.TraceIdentifier;

            await context.Response.WriteAsync(
                JsonSerializer.Serialize(validationProblem, JsonOptions),
                context.RequestAborted);
            return;
        }

        var problem = new ProblemDetails
        {
            Type = typeUri,
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };
        problem.Extensions["traceId"] = context.TraceIdentifier;
        problem.Extensions["correlationId"] = context.TraceIdentifier;

        await context.Response.WriteAsync(
            JsonSerializer.Serialize(problem, JsonOptions),
            context.RequestAborted);
    }

    private (int StatusCode, string TypeUri, string Title, string Detail, IDictionary<string, string[]>? Errors)
        MapException(Exception exception)
    {
        return exception switch
        {
            ValidationException validationException => (
                StatusCodes.Status400BadRequest,
                "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.1",
                "Validation Failed",
                "One or more validation errors occurred.",
                validationException.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(
                        g => g.Key,
                        g => g.Select(e => e.ErrorMessage).Distinct().ToArray())),

            DomainValidationException domainValidationException => (
                StatusCodes.Status400BadRequest,
                "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.1",
                "Validation Failed",
                domainValidationException.Message,
                null),

            UnauthorizedException unauthorizedException => (
                StatusCodes.Status401Unauthorized,
                "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.2",
                "Unauthorized",
                unauthorizedException.Message,
                null),

            NotFoundException notFoundException => (
                StatusCodes.Status404NotFound,
                "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.5",
                "Not Found",
                notFoundException.Message,
                null),

            DomainConflictException conflictException => (
                StatusCodes.Status409Conflict,
                "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.10",
                "Conflict",
                conflictException.Message,
                null),

            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.10",
                "Concurrency Conflict",
                "The resource was modified concurrently by another request. Please retry.",
                null),

            DbUpdateException dbUpdateException when dbUpdateException.InnerException is PostgresException pgEx =>
                pgEx.SqlState switch
                {
                    PostgresErrorCodes.UniqueViolation => (
                        StatusCodes.Status409Conflict,
                        "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.10",
                        "Conflict",
                        "A record with the same unique key already exists.",
                        null),
                    PostgresErrorCodes.ForeignKeyViolation => (
                        StatusCodes.Status409Conflict,
                        "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.10",
                        "Conflict",
                        "The operation violates a referential integrity constraint.",
                        null),
                    PostgresErrorCodes.CheckViolation => (
                        StatusCodes.Status400BadRequest,
                        "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.1",
                        "Validation Failed",
                        "The operation violates a database validation constraint.",
                        null),
                    _ => (
                        StatusCodes.Status500InternalServerError,
                        "https://datatracker.ietf.org/doc/html/rfc9110#section-15.6.1",
                        "Internal Server Error",
                        _environment.IsDevelopment()
                            ? dbUpdateException.Message
                            : "An unexpected database error occurred.",
                        null)
                },

            _ => (
                StatusCodes.Status500InternalServerError,
                "https://datatracker.ietf.org/doc/html/rfc9110#section-15.6.1",
                "Internal Server Error",
                _environment.IsDevelopment()
                    ? exception.Message
                    : "An unexpected error occurred.",
                null)
        };
    }
}
