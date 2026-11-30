using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using PersephonesSentinel.Domain.Exceptions;

namespace PersephonesSentinel.Api.Middleware;

public sealed class DomainExceptionHandler : IExceptionHandler
{
    private readonly ILogger<DomainExceptionHandler> _logger;

    public DomainExceptionHandler(ILogger<DomainExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title, detail) = exception switch
        {
            DomainValidationException validationEx => (
                StatusCodes.Status400BadRequest,
                "Ungültige Eingabe",
                validationEx.Message),
            EntityNotFoundException notFoundEx => (
                StatusCodes.Status404NotFound,
                "Eintrag nicht gefunden",
                notFoundEx.Message),
            BadHttpRequestException badHttpEx => (
                badHttpEx.StatusCode,
                badHttpEx.StatusCode == StatusCodes.Status413PayloadTooLarge
                    ? "Anfrage zu groß"
                    : "Ungültige HTTP-Anfrage",
                badHttpEx.Message),
            _ => (
                StatusCodes.Status500InternalServerError,
                "Unerwarteter Serverfehler",
                "Die Anfrage konnte aufgrund eines internen Fehlers nicht verarbeitet werden.")
        };

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Unhandled exception while processing {Method} {Path}",
                httpContext.Request.Method,
                httpContext.Request.Path);
        }

        httpContext.Response.StatusCode = statusCode;
        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };

        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
        return true;
    }
}
