using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportManagement.Services.Exceptions;

namespace SportManagement.Middlewares;

// ADDED: Services report failures with exceptions; this handler turns them into HTTP status codes
// so controllers do not need their own try/catch blocks.
/// <summary>Maps unhandled service exceptions to ProblemDetails responses with the matching HTTP status code.</summary>
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private const string UnexpectedErrorMessage = "An unexpected error occurred. Please try again later.";
    private readonly IProblemDetailsService _problemDetailsService;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<GlobalExceptionHandler> _logger;

    /// <summary>Initializes the handler with the ProblemDetails writer, environment and logger.</summary>
    /// <param name="problemDetailsService">Writes ProblemDetails responses in the same format as validation errors.</param>
    /// <param name="environment">The hosting environment; Development adds exception details to 500 responses.</param>
    /// <param name="logger">The handler logger.</param>
    public GlobalExceptionHandler(
        IProblemDetailsService problemDetailsService,
        IHostEnvironment environment,
        ILogger<GlobalExceptionHandler> logger)
    {
        _problemDetailsService = problemDetailsService;
        _environment = environment;
        _logger = logger;
    }

    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // RULE: A client that disconnected gets no response body; there is nobody left to read it.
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
            _logger.LogInformation("Request {Method} {Path} failed with {StatusCode}: {Message}",
                httpContext.Request.Method, httpContext.Request.Path, statusCode, exception.Message);

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            // RULE: Mapped exceptions carry messages written for the caller; an unmapped 500 may leak internals, so its message is hidden.
            Detail = statusCode == StatusCodes.Status500InternalServerError ? UnexpectedErrorMessage : exception.Message
        };

        if (statusCode == StatusCodes.Status500InternalServerError && _environment.IsDevelopment())
        {
            problem.Extensions["exception"] = exception.GetType().FullName;
            problem.Extensions["exceptionMessage"] = exception.Message;
        }

        httpContext.Response.StatusCode = statusCode;
        return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }

    private static (int StatusCode, string Title) Map(Exception exception, HttpContext httpContext)
    {
        switch (exception)
        {
            // These types exist only in the project or in EF, and always mean the same thing.
            case ConcurrencyConflictException or DbUpdateConcurrencyException:
                return (StatusCodes.Status409Conflict, "Conflict");
            case PaymentGatewayUnavailableException:
                return (StatusCodes.Status503ServiceUnavailable, "Service Unavailable");
        }

        // RULE: The general .NET exception types below are mapped only when project code threw them. The framework,
        // EF Core and LINQ throw the same types for bugs (for example "Sequence contains no elements" or a missing
        // dictionary key), and those must stay 500 with a hidden message instead of a 4xx that shows internals.
        if (!IsThrownByProjectCode(exception))
            return (StatusCodes.Status500InternalServerError, "Internal Server Error");

        return exception switch
        {
            KeyNotFoundException => (StatusCodes.Status404NotFound, "Not Found"),
            // ArgumentNullException and ArgumentOutOfRangeException derive from ArgumentException.
            ArgumentException => (StatusCodes.Status400BadRequest, "Bad Request"),
            // RULE: RoleGuard throws UnauthorizedAccessException for inactive or wrong-role accounts, which is 403 for a signed-in user.
            // ASSUMPTION: The same exception on an anonymous request means the endpoint is missing [Authorize]; 401 tells the caller to sign in.
            UnauthorizedAccessException when httpContext.User.Identity?.IsAuthenticated != true
                => (StatusCodes.Status401Unauthorized, "Unauthorized"),
            UnauthorizedAccessException => (StatusCodes.Status403Forbidden, "Forbidden"),
            // TEAM-DECISION: Ownership checks throw InvalidOperationException("Only the ... can ...") or
            // "The requester is not allowed to view ..." or "... does not belong to this user."; these are permission failures, so they map to 403.
            InvalidOperationException ex when IsOwnershipFailure(ex.Message) => (StatusCodes.Status403Forbidden, "Forbidden"),
            // RULE: Other InvalidOperationExceptions mean the resource is in the wrong state for the request (e.g. cancelling a cancelled booking).
            InvalidOperationException => (StatusCodes.Status409Conflict, "Conflict"),
            _ => (StatusCodes.Status500InternalServerError, "Internal Server Error")
        };
    }

    /// <summary>
    /// Tells whether the exception was thrown by this project's code. Throw helpers that live on the exception
    /// type itself, such as ArgumentNullException.ThrowIfNull, are skipped so the caller's frame decides.
    /// </summary>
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

    private static bool IsOwnershipFailure(string message) =>
        message.StartsWith("Only the ", StringComparison.Ordinal)
        || message.Contains("is not allowed to view", StringComparison.Ordinal)
        || message.EndsWith("does not belong to this user.", StringComparison.Ordinal);
}
