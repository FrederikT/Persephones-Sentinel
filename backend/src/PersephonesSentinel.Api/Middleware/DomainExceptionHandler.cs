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
        if (httpContext.Response.HasStarted)
        {
            return false;
        }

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
            DomainConflictException conflictEx => (
                StatusCodes.Status409Conflict,
                "Konflikt",
                conflictEx.Message),
            BadHttpRequestException badHttpEx when badHttpEx.StatusCode == StatusCodes.Status413PayloadTooLarge => (
                StatusCodes.Status413PayloadTooLarge,
                "Anfrage zu groß",
                "Die gesendete Anfrage überschreitet die zulässige Größe."),
            BadHttpRequestException badHttpEx when badHttpEx.StatusCode < StatusCodes.Status500InternalServerError => (
                badHttpEx.StatusCode,
                "Ungültige HTTP-Anfrage",
                "Die Anfrage konnte nicht verarbeitet werden."),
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

        await httpContext.Response.WriteAsJsonAsync(
            problemDetails,
            options: null,
            contentType: "application/problem+json",
            cancellationToken: cancellationToken);
        return true;
    }
}
