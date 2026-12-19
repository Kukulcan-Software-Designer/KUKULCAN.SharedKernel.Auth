using System.Data.Common;
using System.Net.Sockets;
using System.Text.Json;
using KUKULCAN.SharedKernel.Auth.Authorization;
using KUKULCAN.SharedKernel.HostAuth.Hosting.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace KUKULCAN.SharedKernel.HostAuth.Hosting.Tests.Http;

[TestFixture]
public sealed class HostAuthProblemDetailsMiddlewareTests
{
    private const string _correlationHeader = "X-Correlation-ID";

    [TestCase(HostAuthFailureKind.InvalidCredentials, 401, "authentication_failed")]
    [TestCase(HostAuthFailureKind.InvalidContext, 403, "access_denied")]
    [TestCase(HostAuthFailureKind.Forbidden, 403, "access_denied")]
    [TestCase(HostAuthFailureKind.DependencyUnavailable, 503, "dependency_unavailable")]
    [TestCase(HostAuthFailureKind.InvalidRequest, 400, "invalid_request")]
    public async Task Invoke_must_map_controlled_failures_to_stable_safe_problem_details(
        HostAuthFailureKind failureKind, int expectedStatus, string expectedCode)
    {
        var exception = new HostAuthFailureException(failureKind, "sensitive internal detail");
        var result = await InvokeAsync(exception);
        using var document = JsonDocument.Parse(result.Body);
        var root = document.RootElement;

        result.StatusCode.Should().Be(expectedStatus);
        result.ContentType.Should().StartWith("application/problem+json");
        root.GetProperty("status").GetInt32().Should().Be(expectedStatus);
        root.GetProperty("code").GetString().Should().Be(expectedCode);
        root.GetProperty("detail").GetString().Should().NotContain("sensitive internal detail");
        result.Body.Should().NotContain("sensitive internal detail");
        root.GetProperty("instance").GetString().Should().Be("/secure/resource");
        root.GetProperty("correlationId").GetString().Should().NotBeNullOrWhiteSpace();
        root.GetProperty("correlationId").GetString().Should().Be(result.CorrelationId);
        result.CacheControl.Should().Be("no-store");
    }

    [Test]
    public async Task Invoke_must_preserve_authentication_challenge_header_when_mapping_a_thrown_failure()
    {
        var context = CreateContext();
        var middleware = CreateMiddleware(httpContext =>
        {
            httpContext.Response.Headers.WWWAuthenticate = "Bearer realm=\"hostauth\"";
            return Task.FromException(new HostAuthFailureException(
                HostAuthFailureKind.InvalidCredentials, "invalid credentials"));
        });

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        context.Response.Headers.WWWAuthenticate.ToString().Should().Be("Bearer realm=\"hostauth\"");
        context.Response.ContentType.Should().StartWith("application/problem+json");
    }

    [Test]
    public async Task Invoke_must_not_distinguish_unknown_users_from_incorrect_credentials()
    {
        var unknownUser = await InvokeAsync(new HostAuthFailureException(
            HostAuthFailureKind.InvalidCredentials, "Auth.InvalidCredentials: user does not exist"));
        var incorrectPassword = await InvokeAsync(new HostAuthFailureException(
            HostAuthFailureKind.InvalidCredentials, "Auth.InvalidCredentials: password mismatch"));
        using var unknownDocument = JsonDocument.Parse(unknownUser.Body);
        using var passwordDocument = JsonDocument.Parse(incorrectPassword.Body);

        unknownUser.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        incorrectPassword.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        unknownDocument.RootElement.GetProperty("code").GetString().Should().Be("authentication_failed");
        passwordDocument.RootElement.GetProperty("code").GetString().Should().Be("authentication_failed");
        unknownDocument.RootElement.GetProperty("title").GetString()
            .Should().Be(passwordDocument.RootElement.GetProperty("title").GetString());
        unknownDocument.RootElement.GetProperty("detail").GetString()
            .Should().Be(passwordDocument.RootElement.GetProperty("detail").GetString());
        unknownUser.Body.Should().NotContain("user does not exist");
        incorrectPassword.Body.Should().NotContain("password mismatch");
    }

    [Test]
    public async Task Invoke_must_map_unknown_failure_kinds_to_generic_500()
    {
        var result = await InvokeAsync(new HostAuthFailureException((HostAuthFailureKind)999, "internal detail"));
        using var document = JsonDocument.Parse(result.Body);

        result.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        document.RootElement.GetProperty("code").GetString().Should().Be("internal_error");
    }

    [Test]
    public async Task Invoke_must_map_unclassified_exceptions_to_generic_500_without_leaking_details()
    {
        var result = await InvokeAsync(new InvalidOperationException("SQL Server connection string and password=secret"));
        using var document = JsonDocument.Parse(result.Body);

        result.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        document.RootElement.GetProperty("code").GetString().Should().Be("internal_error");
        result.Body.Should().NotContain("SQL Server");
        result.Body.Should().NotContain("password=secret");
        result.Body.Should().NotContain("InvalidOperationException");
    }

    [Test]
    public async Task Invoke_must_preserve_internal_classification_in_correlated_diagnostics()
    {
        const string correlationId = "diagnostic-123";
        var logger = new CapturingLogger<HostAuthProblemDetailsMiddleware>();
        var context = CreateContext();
        context.Request.Headers[_correlationHeader] = correlationId;
        var exception = new HostAuthFailureException(
            HostAuthFailureKind.DependencyUnavailable, "provider endpoint and connection detail");
        var middleware = new HostAuthProblemDetailsMiddleware(
            _ => Task.FromException(exception), logger);

        await middleware.InvokeAsync(context);

        var failureLog = logger.Entries.Single(entry => entry.Any(item => item.Key == "FailureKind"));
        failureLog.Single(item => item.Key == "FailureKind").Value.Should().Be("DependencyUnavailable");
        failureLog.Single(item => item.Key == "CorrelationId").Value.Should().Be(correlationId);
        failureLog.Single(item => item.Key == "Operation").Value.Should().Be("http.request");
        failureLog.Single(item => item.Key == "ElapsedMilliseconds").Value.Should().NotBeNull();
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        var publicBody = await reader.ReadToEndAsync();
        publicBody.Should().NotContain("provider endpoint");
        publicBody.Should().NotContain("connection detail");
    }

    [Test]
    public async Task Invoke_must_propagate_cancellation_without_mapping_it_to_an_http_error()
    {
        var exception = new OperationCanceledException("request cancelled");
        var context = CreateContext();
        var middleware = CreateMiddleware(_ => Task.FromException(exception));

        var act = () => middleware.InvokeAsync(context);

        await act.Should().ThrowAsync<OperationCanceledException>();
        context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        context.Response.Body.Length.Should().Be(0);
    }

    [Test]
    public async Task Invoke_must_propagate_a_valid_inbound_correlation_identifier()
    {
        const string correlationId = "req-2026_12.19-abc123";
        var result = await InvokeAsync(null, correlationId);
        result.CorrelationId.Should().Be(correlationId);
    }

    [TestCase("")]
    [TestCase("invalid value with spaces")]
    [TestCase("<script>alert(1)</script>")]
    [TestCase("a\nb")]
    [TestCase("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task Invoke_must_replace_an_invalid_inbound_correlation_identifier(string invalidCorrelationId)
    {
        var result = await InvokeAsync(null, invalidCorrelationId);
        result.CorrelationId.Should().NotBe(invalidCorrelationId);
        result.CorrelationId.Should().MatchRegex("^[A-Za-z0-9._-]{1,128}$");
    }

    [Test]
    public async Task Invoke_must_replace_multiple_inbound_correlation_identifiers()
    {
        var context = CreateContext();
        context.Request.Headers[_correlationHeader] = new[] { "first", "second" };
        var middleware = CreateMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        context.Response.Headers[_correlationHeader].ToString().Should().NotBe("first,second");
        context.Response.Headers[_correlationHeader].ToString().Should().MatchRegex("^[A-Za-z0-9._-]{1,128}$");
    }

    [Test]
    public async Task Invoke_must_generate_a_safe_identifier_when_the_trace_identifier_is_invalid()
    {
        var context = CreateContext();
        context.TraceIdentifier = "invalid trace identifier";
        var middleware = CreateMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        context.Response.Headers[_correlationHeader].ToString().Should().MatchRegex("^[A-Za-z0-9._-]{1,128}$");
        context.Response.Headers[_correlationHeader].ToString().Should().NotBe("invalid trace identifier");
    }

    [TestCase(StatusCodes.Status400BadRequest, "invalid_request")]
    [TestCase(StatusCodes.Status401Unauthorized, "authentication_failed")]
    [TestCase(StatusCodes.Status403Forbidden, "access_denied")]
    [TestCase(StatusCodes.Status500InternalServerError, "internal_error")]
    [TestCase(StatusCodes.Status503ServiceUnavailable, "dependency_unavailable")]
    public async Task UseHostAuthProblemDetails_must_map_empty_error_status_responses_to_problem_details(
        int statusCode, string expectedCode)
    {
        var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        var builder = new ApplicationBuilder(services);
        builder.UseHostAuthProblemDetails();
        builder.Run(context =>
        {
            context.Response.StatusCode = statusCode;
            if (statusCode == StatusCodes.Status401Unauthorized)
            {
                context.Response.Headers.WWWAuthenticate = "Bearer";
            }

            return Task.CompletedTask;
        });
        var pipeline = builder.Build();
        var context = CreateContext();

        await pipeline(context);
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        var body = await reader.ReadToEndAsync();
        using var document = JsonDocument.Parse(body);

        context.Response.StatusCode.Should().Be(statusCode);
        context.Response.ContentType.Should().StartWith("application/problem+json");
        document.RootElement.GetProperty("code").GetString().Should().Be(expectedCode);
        document.RootElement.GetProperty("correlationId").GetString()
            .Should().Be(context.Response.Headers[_correlationHeader].ToString());
        if (statusCode == StatusCodes.Status401Unauthorized)
        {
            context.Response.Headers.WWWAuthenticate.ToString().Should().Be("Bearer");
        }
    }

    [Test]
    public async Task UseHostAuthProblemDetails_must_not_rewrite_unmapped_status_codes()
    {
        var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        var builder = new ApplicationBuilder(services);
        builder.UseHostAuthProblemDetails();
        builder.Run(context =>
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        });
        var pipeline = builder.Build();
        var context = CreateContext();

        await pipeline(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status404NotFound);
        context.Response.ContentType.Should().BeNull();
        context.Response.Body.Length.Should().Be(0);
    }

    [Test]
    public void UseHostAuthProblemDetails_must_register_the_middleware()
    {
        var services = new ServiceCollection().BuildServiceProvider();
        var app = new ApplicationBuilder(services);

        app.UseHostAuthProblemDetails().Should().BeSameAs(app);
    }

    [Test]
    public void UseHostAuthProblemDetails_must_reject_a_null_application_builder()
    {
        var act = () => HostAuthApplicationBuilderExtensions.UseHostAuthProblemDetails(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Test]
    public async Task Invoke_must_return_correlation_header_even_when_downstream_succeeds()
    {
        var result = await InvokeAsync(null);
        result.CorrelationId.Should().NotBeNullOrWhiteSpace();
    }

    [TestCaseSource(nameof(AuthContextFailures))]
    public async Task Invoke_must_map_known_auth_context_failures_to_access_denied(Exception exception)
    {
        var result = await InvokeAsync(exception);
        using var document = JsonDocument.Parse(result.Body);
        result.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        document.RootElement.GetProperty("code").GetString().Should().Be("access_denied");
        result.Body.Should().NotContain(exception.Message);
    }

    [TestCaseSource(nameof(AuthAuthorizationFailures))]
    public async Task Invoke_must_map_known_auth_authorization_failures_to_access_denied(Exception exception)
    {
        var result = await InvokeAsync(exception);
        using var document = JsonDocument.Parse(result.Body);
        result.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        document.RootElement.GetProperty("code").GetString().Should().Be("access_denied");
        result.Body.Should().NotContain(exception.Message);
    }

    [TestCaseSource(nameof(DependencyFailures))]
    public async Task Invoke_must_map_known_dependency_failures_to_503(Exception exception)
    {
        var result = await InvokeAsync(exception);
        using var document = JsonDocument.Parse(result.Body);
        result.StatusCode.Should().Be(StatusCodes.Status503ServiceUnavailable);
        document.RootElement.GetProperty("code").GetString().Should().Be("dependency_unavailable");
        result.Body.Should().NotContain(exception.Message);
    }

    [TestCase(HostAuthFailureKind.InvalidCredentials)]
    [TestCase(HostAuthFailureKind.InvalidContext)]
    [TestCase(HostAuthFailureKind.Forbidden)]
    [TestCase(HostAuthFailureKind.InvalidRequest)]
    public async Task Invoke_must_prioritize_nested_dependency_failures_over_controlled_failure_kind(
        HostAuthFailureKind outerFailureKind)
    {
        var exception = new HostAuthFailureException(
            outerFailureKind,
            "controlled failure containing a dependency failure",
            new TestDatabaseException());

        var result = await InvokeAsync(exception);
        using var document = JsonDocument.Parse(result.Body);

        result.StatusCode.Should().Be(StatusCodes.Status503ServiceUnavailable);
        document.RootElement.GetProperty("code").GetString().Should().Be("dependency_unavailable");
        result.Body.Should().NotContain("database provider detail");
        result.Body.Should().NotContain("controlled failure containing");
    }

    [Test]
    public async Task Invoke_must_find_nested_dependency_failures_inside_aggregate_controlled_failures()
    {
        var exception = new HostAuthFailureException(
            HostAuthFailureKind.InvalidCredentials,
            "credential operation failed",
            new AggregateException("provider operation failed", new IOException("database stream detail")));

        var result = await InvokeAsync(exception);
        using var document = JsonDocument.Parse(result.Body);

        result.StatusCode.Should().Be(StatusCodes.Status503ServiceUnavailable);
        document.RootElement.GetProperty("code").GetString().Should().Be("dependency_unavailable");
        result.Body.Should().NotContain("database stream detail");
    }

    private static IEnumerable<Exception> AuthContextFailures =>
    [
        new AuthTenantContextMismatchException(),
        new AuthTenantMembershipException(),
        new AuthActorUnavailableException()
    ];

    private static IEnumerable<Exception> AuthAuthorizationFailures =>
    [
        new AuthAuthorizationDeniedException("sensitive permission detail"),
        new AuthRoleUnavailableException(),
        new AuthRoleAssignmentUnavailableException()
    ];

    private static IEnumerable<Exception> DependencyFailures =>
    [
        new TimeoutException("dependency timeout detail"),
        new HttpRequestException("provider endpoint detail"),
        new AggregateException("aggregate provider detail", new IOException("database stream detail")),
        new TestDatabaseException(),
        new SocketException((int)SocketError.TimedOut)
    ];

    private static async Task<ResponseSnapshot> InvokeAsync(Exception? exception, string? correlationId = null)
    {
        var context = CreateContext();
        if (correlationId is not null)
        {
            context.Request.Headers[_correlationHeader] = correlationId;
        }

        var middleware = CreateMiddleware(_ => exception is null
            ? Task.CompletedTask
            : Task.FromException(exception));

        await middleware.InvokeAsync(context);
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        var body = await reader.ReadToEndAsync();

        return new ResponseSnapshot(context.Response.StatusCode, body, context.Response.ContentType,
            context.Response.Headers[_correlationHeader].ToString(),
            context.Response.Headers.CacheControl.ToString());
    }

    private static DefaultHttpContext CreateContext()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/secure/resource";
        context.Response.Body = new MemoryStream();
        return context;
    }

    [Test]
    public async Task Invoke_must_restore_the_correlation_header_when_response_starting()
    {
        var context = CreateContext();
        var feature = new CallbackResponseFeature();
        context.Features.Set<IHttpResponseFeature>(feature);
        var middleware = CreateMiddleware(_ => feature.TriggerOnStartingAsync());

        await middleware.InvokeAsync(context);

        context.Response.Headers[_correlationHeader].ToString().Should().Be(context.TraceIdentifier);
    }

    [Test]
    public async Task Invoke_must_rethrow_when_the_response_has_already_started()
    {
        var context = CreateContext();
        context.Features.Set<IHttpResponseFeature>(new StartedResponseFeature());
        var middleware = CreateMiddleware(_ => Task.FromException(new InvalidOperationException("late failure")));

        var act = () => middleware.InvokeAsync(context);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<IReadOnlyList<KeyValuePair<string, object?>>> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (state is IReadOnlyList<KeyValuePair<string, object?>> values)
            {
                Entries.Add(values);
            }
        }

        private sealed class NullScope : IDisposable
        {
            public static NullScope Instance { get; } = new();
            public void Dispose() { }
        }
    }

    private sealed class TestDatabaseException : DbException
    {
        public TestDatabaseException() : base("database provider detail") { }
    }

    private sealed class CallbackResponseFeature : IHttpResponseFeature
    {
        private readonly List<(Func<object, Task> Callback, object State)> _callbacks = [];

        public int StatusCode { get; set; } = StatusCodes.Status200OK;
        public string? ReasonPhrase { get; set; }
        public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();
        public Stream Body { get; set; } = new MemoryStream();
        public bool HasStarted { get; private set; }

        public void OnStarting(Func<object, Task> callback, object state) => _callbacks.Add((callback, state));
        public void OnCompleted(Func<object, Task> callback, object state) { }

        public async Task TriggerOnStartingAsync()
        {
            for (var index = _callbacks.Count - 1; index >= 0; index--)
            {
                await _callbacks[index].Callback(_callbacks[index].State);
            }

            HasStarted = true;
        }
    }

    private sealed class StartedResponseFeature : IHttpResponseFeature
    {
        public int StatusCode { get; set; } = StatusCodes.Status200OK;
        public string? ReasonPhrase { get; set; }
        public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();
        public Stream Body { get; set; } = new MemoryStream();
        public bool HasStarted => true;
        public void OnStarting(Func<object, Task> callback, object state) { }
        public void OnCompleted(Func<object, Task> callback, object state) { }
    }

    private static HostAuthProblemDetailsMiddleware CreateMiddleware(RequestDelegate next) =>
        new(next, NullLogger<HostAuthProblemDetailsMiddleware>.Instance);

    private sealed record ResponseSnapshot(
        int StatusCode, string Body, string? ContentType, string? CorrelationId, string? CacheControl);
}
