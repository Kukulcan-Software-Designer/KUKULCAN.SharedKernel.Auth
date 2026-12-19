using System.Data.Common;
using System.Diagnostics;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using KUKULCAN.SharedKernel.Auth.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;

namespace KUKULCAN.SharedKernel.HostAuth.Hosting.Http;

/// <summary>
/// Adds a validated correlation identifier to each response and maps failures to safe
/// RFC 9457 Problem Details without exposing internal exception information.
/// </summary>
public sealed class HostAuthProblemDetailsMiddleware
{
    /// <summary>The request and response header used for correlation.</summary>
    public const string CorrelationHeaderName = "X-Correlation-ID";

    /// <summary>The validated correlation identifier stored in <see cref="HttpContext.Items"/>.</summary>
    public const string CorrelationItemKey = "KUKULCAN.HostAuth.CorrelationId";

    private const int _maximumCorrelationLength = 128;
    private readonly RequestDelegate _next;
    private readonly ILogger<HostAuthProblemDetailsMiddleware> _logger;

    /// <summary>Creates the middleware.</summary>
    public HostAuthProblemDetailsMiddleware(
        RequestDelegate next,
        ILogger<HostAuthProblemDetailsMiddleware> logger)
    {
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(logger);
        _next = next;
        _logger = logger;
    }

    /// <summary>Processes the request and maps unhandled failures to a safe Problem Details response.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var startedTimestamp = Stopwatch.GetTimestamp();
        var correlationId = ResolveCorrelationId(context.Request.Headers[CorrelationHeaderName], context.TraceIdentifier);
        context.TraceIdentifier = correlationId;
        context.Items[CorrelationItemKey] = correlationId;
        context.Response.Headers[CorrelationHeaderName] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[CorrelationHeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using var scope = _logger.BeginScope(new Dictionary<string, object>
        {
            ["CorrelationId"] = correlationId
        });

        try
        {
            await _next(context).ConfigureAwait(false);
            var statusFailure = ClassifyStatusCode(context.Response.StatusCode);
            var statusClassification = statusFailure is null
                ? "None"
                : statusFailure.Kind?.ToString() ?? "Unexpected";
            _logger.LogInformation(
                "HostAuth HTTP request completed. Operation: {Operation}; Outcome: {Outcome}; Classification: {Classification}; StatusCode: {StatusCode}; ElapsedMilliseconds: {ElapsedMilliseconds}; CorrelationId: {CorrelationId}",
                "http.request",
                context.Response.StatusCode >= 400 ? "http_error" : "succeeded",
                statusClassification,
                context.Response.StatusCode,
                Stopwatch.GetElapsedTime(startedTimestamp).TotalMilliseconds,
                correlationId);
        }
        catch (OperationCanceledException)
        {
            // Cancellation is a control-flow signal, not an authentication or server failure.
            _logger.LogInformation(
                "HostAuth HTTP request cancelled. Operation: {Operation}; Outcome: {Outcome}; ElapsedMilliseconds: {ElapsedMilliseconds}; CorrelationId: {CorrelationId}",
                "http.request",
                "cancelled",
                Stopwatch.GetElapsedTime(startedTimestamp).TotalMilliseconds,
                correlationId);
            throw;
        }
        catch (Exception exception)
        {
            if (context.Response.HasStarted)
            {
                _logger.LogError(exception,
                    "HostAuth HTTP request failed after the response started. Operation: {Operation}; Classification: {Classification}; ElapsedMilliseconds: {ElapsedMilliseconds}; CorrelationId: {CorrelationId}",
                    "http.request",
                    "response_started_failure",
                    Stopwatch.GetElapsedTime(startedTimestamp).TotalMilliseconds,
                    correlationId);
                throw;
            }

            var failure = Classify(exception);
            _logger.LogError(exception,
                "HostAuth HTTP request failed. Operation: {Operation}; Classification: {FailureKind}; Method: {Method}; ElapsedMilliseconds: {ElapsedMilliseconds}; CorrelationId: {CorrelationId}",
                "http.request",
                failure.Kind?.ToString() ?? "Unexpected",
                context.Request.Method,
                Stopwatch.GetElapsedTime(startedTimestamp).TotalMilliseconds,
                correlationId);

            // Clearing a partially written response must not discard an authentication challenge
            // already established by downstream authentication middleware.
            var authenticationChallenges = context.Response.Headers.WWWAuthenticate;
            context.Response.Clear();
            if (!StringValues.IsNullOrEmpty(authenticationChallenges))
            {
                context.Response.Headers.WWWAuthenticate = authenticationChallenges;
            }

            context.Response.Headers[CorrelationHeaderName] = correlationId;
            context.Response.StatusCode = failure.StatusCode;
            context.Response.ContentType = "application/problem+json; charset=utf-8";
            context.Response.Headers.CacheControl = "no-store";

            var problem = new ProblemDetails
            {
                Type = "about:blank",
                Title = failure.Title,
                Status = failure.StatusCode,
                Detail = failure.Detail,
                Instance = context.Request.Path.Value
            };
            problem.Extensions["code"] = failure.PublicCode;
            problem.Extensions["correlationId"] = correlationId;

            await JsonSerializer.SerializeAsync(
                context.Response.Body,
                problem,
                new JsonSerializerOptions(JsonSerializerDefaults.Web),
                context.RequestAborted).ConfigureAwait(false);
        }
    }

    internal static Task WriteStatusCodeProblemDetailsAsync(HttpContext context)
    {
        var failure = ClassifyStatusCode(context.Response.StatusCode);
        if (failure is null)
        {
            return Task.CompletedTask;
        }

        var correlationId = context.TraceIdentifier;

        context.Response.ContentType = "application/problem+json; charset=utf-8";
        context.Response.Headers.CacheControl = "no-store";

        var problem = new ProblemDetails
        {
            Type = "about:blank",
            Title = failure.Title,
            Status = failure.StatusCode,
            Detail = failure.Detail,
            Instance = context.Request.Path.Value
        };
        problem.Extensions["code"] = failure.PublicCode;
        problem.Extensions["correlationId"] = correlationId;

        return JsonSerializer.SerializeAsync(
            context.Response.Body,
            problem,
            new JsonSerializerOptions(JsonSerializerDefaults.Web),
            context.RequestAborted);
    }

    private static PublicFailure? ClassifyStatusCode(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => new(
            StatusCodes.Status400BadRequest, "Invalid request", "The request could not be processed.",
            "invalid_request", HostAuthFailureKind.InvalidRequest),
        StatusCodes.Status401Unauthorized => new(
            StatusCodes.Status401Unauthorized, "Authentication failed", "The supplied credentials could not be validated.",
            "authentication_failed", HostAuthFailureKind.InvalidCredentials),
        StatusCodes.Status403Forbidden => new(
            StatusCodes.Status403Forbidden, "Access denied", "The request is not authorized.",
            "access_denied", HostAuthFailureKind.Forbidden),
        StatusCodes.Status500InternalServerError => _internalFailure,
        StatusCodes.Status503ServiceUnavailable => new(
            StatusCodes.Status503ServiceUnavailable, "Service unavailable", "A required security dependency is currently unavailable.",
            "dependency_unavailable", HostAuthFailureKind.DependencyUnavailable),
        _ => null
    };

    private static PublicFailure Classify(Exception exception)
    {
        // Infrastructure failures take precedence over a controlled outer classification.
        // A database/network failure must never be reported as invalid credentials or access denied.
        if (IsDependencyFailure(exception))
        {
            return new(
                StatusCodes.Status503ServiceUnavailable,
                "Service unavailable",
                "A required security dependency is currently unavailable.",
                "dependency_unavailable",
                HostAuthFailureKind.DependencyUnavailable);
        }

        if (exception is HostAuthFailureException hostAuthFailure)
        {
            return hostAuthFailure.Kind switch
            {
                HostAuthFailureKind.InvalidCredentials => new(
                    StatusCodes.Status401Unauthorized,
                    "Authentication failed",
                    "The supplied credentials could not be validated.",
                    "authentication_failed",
                    hostAuthFailure.Kind),
                HostAuthFailureKind.InvalidContext or HostAuthFailureKind.Forbidden => new(
                    StatusCodes.Status403Forbidden,
                    "Access denied",
                    "The request is not authorized.",
                    "access_denied",
                    hostAuthFailure.Kind),
                HostAuthFailureKind.DependencyUnavailable => new(
                    StatusCodes.Status503ServiceUnavailable,
                    "Service unavailable",
                    "A required security dependency is currently unavailable.",
                    "dependency_unavailable",
                    hostAuthFailure.Kind),
                HostAuthFailureKind.InvalidRequest => new(
                    StatusCodes.Status400BadRequest,
                    "Invalid request",
                    "The request could not be processed.",
                    "invalid_request",
                    hostAuthFailure.Kind),
                _ => _internalFailure
            };
        }

        if (exception is AuthTenantContextMismatchException or
            AuthTenantMembershipException or
            AuthActorUnavailableException)
        {
            return new(
                StatusCodes.Status403Forbidden,
                "Access denied",
                "The request is not authorized.",
                "access_denied",
                HostAuthFailureKind.InvalidContext);
        }

        if (exception is AuthAuthorizationException)
        {
            return new(
                StatusCodes.Status403Forbidden,
                "Access denied",
                "The request is not authorized.",
                "access_denied",
                HostAuthFailureKind.Forbidden);
        }

        return _internalFailure;
    }

    private static bool IsDependencyFailure(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is DbException or TimeoutException or HttpRequestException or IOException or SocketException)
            {
                return true;
            }

            if (current is AggregateException aggregate &&
                aggregate.Flatten().InnerExceptions.Any(IsDependencyFailure))
            {
                return true;
            }
        }

        return false;
    }

    private static string ResolveCorrelationId(StringValues values, string traceIdentifier)
    {
        if (values.Count == 1 && IsValidCorrelationId(values[0]))
        {
            return values[0]!;
        }

        return IsValidCorrelationId(traceIdentifier)
            ? traceIdentifier
            : Guid.NewGuid().ToString("N");
    }

    private static bool IsValidCorrelationId(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > _maximumCorrelationLength)
        {
            return false;
        }

        foreach (var character in value)
        {
            if (!(character is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '.' or '_' or '-'))
            {
                return false;
            }
        }

        return true;
    }

    private static readonly PublicFailure _internalFailure = new(
        StatusCodes.Status500InternalServerError,
        "An unexpected error occurred",
        "The server could not complete the request.",
        "internal_error",
        null);

    private sealed record PublicFailure(
        int StatusCode,
        string Title,
        string Detail,
        string PublicCode,
        HostAuthFailureKind? Kind);
}
