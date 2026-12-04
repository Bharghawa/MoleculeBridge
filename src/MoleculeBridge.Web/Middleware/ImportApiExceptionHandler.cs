using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using MoleculeBridge.Infrastructure.Ingestion;

namespace MoleculeBridge.Web.Middleware;

public sealed class ImportApiExceptionHandler(ILogger<ImportApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var isMolecularPropertyApi = httpContext.Request.Path.StartsWithSegments("/api/molecular-properties");
        if ((httpContext.Request.Path.StartsWithSegments("/api/validation")
             || httpContext.Request.Path.StartsWithSegments("/api/reconciliation")
             || httpContext.Request.Path.StartsWithSegments("/api/evaluations")
             || isMolecularPropertyApi)
            && exception is ArgumentException validationArgument)
        {
            logger.LogWarning(validationArgument, "Rejected scientific API request.");
            httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
            await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = isMolecularPropertyApi
                    ? "Invalid molecular-property request"
                    : httpContext.Request.Path.StartsWithSegments("/api/reconciliation")
                        ? "Invalid reconciliation request"
                        : httpContext.Request.Path.StartsWithSegments("/api/evaluations")
                            ? "Invalid evaluation request"
                            : "Invalid validation request",
                Detail = validationArgument.Message,
                Instance = httpContext.Request.Path,
            }, cancellationToken);
            return true;
        }

        if (isMolecularPropertyApi && exception is KeyNotFoundException)
        {
            httpContext.Response.StatusCode = StatusCodes.Status404NotFound;
            await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Evaluation plan not found",
                Detail = exception.Message,
                Instance = httpContext.Request.Path,
            }, cancellationToken);
            return true;
        }

        if (isMolecularPropertyApi && exception is InvalidOperationException)
        {
            httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
            await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Molecular-property workflow conflict",
                Detail = exception.Message,
                Instance = httpContext.Request.Path,
            }, cancellationToken);
            return true;
        }

        var (statusCode, title, detail) = exception switch
        {
            ImportAdapterNotFoundException => (400, "Unsupported import adapter", "Select one of the registered import adapters."),
            ImportFileTooLargeException => (413, "File too large", exception.Message),
            ImportFileChangedException => (409, "File changed", exception.Message),
            DuplicateImportException => (409, "Duplicate import", exception.Message),
            ImportClassificationException => (400, "Classification mismatch", exception.Message),
            NotSupportedException => (415, "Unsupported file type", exception.Message),
            ArgumentException or InvalidDataException => (400, "Invalid import request", exception.Message),
            _ => (0, string.Empty, string.Empty),
        };

        if (statusCode == 0)
        {
            return false;
        }

        logger.LogWarning(exception, "Rejected import API request with {StatusCode}.", statusCode);
        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path,
        }, cancellationToken);
        return true;
    }
}
