using System.Security.Cryptography;
using KUKULCAN.SharedKernel.Auth.Authorization;
using KUKULCAN.SharedKernel.Database.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace KUKULCAN.SharedKernel.HostAuth.Tests.Infrastructure;

public sealed class HostAuthTestWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly HostAuthTestIdentityFixture _identity = new();
    private readonly ManualTimeProvider _timeProvider =
        new(HostAuthTestIdentityFixture.FixedUtcNow);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.Sources.Clear();
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Logging:LogLevel:Default"] = "Critical",
                ["AllowedHosts"] = "*"
            });
        });

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(_timeProvider);

            services.RemoveAll<ITenantContext>();
            services.AddScoped<ITenantContext>(
                _ => new TestTenantContext(_identity.TenantIdValue));

            services.RemoveAll<IAuthActorContext>();
            services.AddScoped<IAuthActorContext>(
                _ => new TestActorContext(_identity.UserIdValue));

            services.AddSingleton(_identity);
            services.AddSingleton<EphemeralSigningMaterial>();
        });
    }
}

public sealed class HostAuthTestIdentityFixture
{
    public static readonly DateTimeOffset FixedUtcNow =
        new(2031, 2, 3, 4, 5, 6, TimeSpan.Zero);

    public static readonly Guid UserId =
        Guid.Parse("a4f6b6d2-70a3-4f2c-9b41-2a7f9e1d1001");

    public static readonly Guid TenantId =
        Guid.Parse("b5a7c7e3-81b4-4a3d-8c52-3b8f0f2e2002");

    public Guid UserIdValue => UserId;
    public Guid TenantIdValue => TenantId;
    public string Email => "hostauth.test-user@hostauth.invalid";
}

public sealed class TestTenantContext(Guid tenantId) : ITenantContext
{
    public Guid TenantId { get; } = tenantId;
}

public sealed class TestActorContext(Guid actorId) : IAuthActorContext
{
    public Guid ActorId { get; } = actorId;
}

/// <summary>Creates a new in-memory RSA key for each test host; it is never persisted.</summary>
public sealed class EphemeralSigningMaterial : IDisposable
{
    public RSA Key { get; } = RSA.Create(2048);

    public void Dispose() => Key.Dispose();
}

internal sealed class ManualTimeProvider(DateTimeOffset initialUtcNow) : TimeProvider
{
    private long _utcTicks = initialUtcNow.UtcTicks;

    public override DateTimeOffset GetUtcNow() =>
        new(Interlocked.Read(ref _utcTicks), TimeSpan.Zero);
}
