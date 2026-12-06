using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportManagement.Services.Exceptions;

namespace SportManagement.Middlewares;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private const string UnexpectedErrorMessage = "An unexpected error occurred. Please try again later.";
    private readonly IProblemDetailsService _problemDetailsService;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<GlobalExceptionHandler> _logger;
    public GlobalExceptionHandler(IProblemDetailsService problemDetailsService, IHostEnvironment environment, ILogger<GlobalExceptionHandler> logger)
    {
        _problemDetailsService = problemDetailsService;
        _environment = environment;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            _logger.LogDebug("Request {Method} {Path} was cancelled by the client.", httpContext.Request.Method, httpContext.Request.Path);
            httpContext.Response.StatusCode = 499;
            return true;
        }
        var (statusCode, title) = Map(exception, httpContext);
        var isServerError = statusCode >= StatusCodes.Status500InternalServerError;
        if (isServerError)
            _logger.LogError(exception, "Unhandled exception for {Method} {Path}.", httpContext.Request.Method, httpContext.Request.Path);
        else
            _logger.LogInformation("Request {Method} {Path} failed with {StatusCode}: {Message}", httpContext.Request.Method, httpContext.Request.Path, statusCode, exception.Message);
        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = statusCode == StatusCodes.Status500InternalServerError ? UnexpectedErrorMessage : exception.Message
        };
        if (statusCode == StatusCodes.Status500InternalServerError && _environment.IsDevelopment())
        {
            problem.Extensions["exception"] = exception.GetType().FullName;
            problem.Extensions["exceptionMessage"] = exception.Message;
        }
        httpContext.Response.StatusCode = statusCode;
        if (await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        }))
            return true;

        // FIXED: The ProblemDetails writer refuses requests whose Accept header excludes JSON (Swagger sends
        // "accept: text/plain"); the framework then wrote a generic 500 body under the real status code.
        problem.Type ??= $"https://tools.ietf.org/html/rfc9110#section-15.{(statusCode >= 500 ? 6 : 5)}";
        problem.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;
        await httpContext.Response.WriteAsJsonAsync(problem, (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json", cancellationToken);
        return true;
    }

    private static (int StatusCode, string Title) Map(Exception exception, HttpContext httpContext)
    {
        switch (exception)
        {
            case ConcurrencyConflictException or DbUpdateConcurrencyException:
                return (StatusCodes.Status409Conflict, "Conflict");
            case PaymentGatewayUnavailableException:
                return (StatusCodes.Status503ServiceUnavailable, "Service Unavailable");
        }
        if (!IsThrownByProjectCode(exception)) return (StatusCodes.Status500InternalServerError, "Internal Server Error");

        return exception switch
        {
            KeyNotFoundException => (StatusCodes.Status404NotFound, "Not Found"),
            ArgumentException => (StatusCodes.Status400BadRequest, "Bad Request"),
            UnauthorizedAccessException when httpContext.User.Identity?.IsAuthenticated != true
                => (StatusCodes.Status401Unauthorized, "Unauthorized"),
            UnauthorizedAccessException => (StatusCodes.Status403Forbidden, "Forbidden"),
            InvalidOperationException ex when IsOwnershipFailure(ex.Message) => (StatusCodes.Status403Forbidden, "Forbidden"),
            InvalidOperationException => (StatusCodes.Status409Conflict, "Conflict"),
            _ => (StatusCodes.Status500InternalServerError, "Internal Server Error")
        };
    }
    private static bool IsThrownByProjectCode(Exception exception)
    {
        var projectAssembly = typeof(GlobalExceptionHandler).Assembly;
        foreach (var frame in new StackTrace(exception, false).GetFrames())
        {
            var declaringType = frame.GetMethod()?.DeclaringType;
            if (declaringType is null)
                continue;
            if (declaringType.IsAssignableFrom(exception.GetType()) && typeof(Exception).IsAssignableFrom(declaringType))
                continue;
            return declaringType.Assembly == projectAssembly;
        }

        return false;
    }

    private static bool IsOwnershipFailure(string message) => message.StartsWith("Only the ", StringComparison.Ordinal) || message.Contains("is not allowed to view", StringComparison.Ordinal) || message.EndsWith("does not belong to this user.", StringComparison.Ordinal);
}
