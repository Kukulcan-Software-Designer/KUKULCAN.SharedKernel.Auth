using System.Reflection;
using FluentAssertions;
using KUKULCAN.SharedKernel.Auth.Persistence;
using NUnit.Framework;

namespace KUKULCAN.SharedKernel.Auth.UnitTests;

[TestFixture]
public sealed class IdentityLifecycleAuditContractTests
{
    private static readonly Assembly AuthAssembly = typeof(AuthDbContext).Assembly;

    [Test]
    public void IdentityAuditEvent_ExposesTheApprovedPersistentContract()
    {
        var eventType = AuthAssembly.GetType(
            "KUKULCAN.SharedKernel.Auth.Entities.AuthIdentityAuditEventEntity");

        eventType.Should().NotBeNull("identity operations require a persistent audit event");

        AssertProperty(eventType!, "EventId", typeof(Guid));
        AssertProperty(eventType!, "UserId", typeof(Guid?));
        AssertProperty(eventType!, "ActorId", typeof(Guid?));
        AssertProperty(eventType!, "Operation", typeof(string));
        AssertProperty(eventType!, "OccurredAtUtc", typeof(DateTimeOffset));
        AssertProperty(eventType!, "Result", typeof(string));
        AssertProperty(eventType!, "Reason", typeof(string));
        eventType!.GetProperty("Provider", BindingFlags.Public | BindingFlags.Instance).Should().BeNull("provider metadata is not part of the current audit contract");
        AssertProperty(eventType!, "CorrelationId", typeof(Guid?));
    }

    [Test]
    public void AuthDbContext_ExposesIdentityAuditEventsForTransactionalPersistence()
    {
        var property = typeof(AuthDbContext).GetProperty(
            "IdentityAuditEvents",
            BindingFlags.Public | BindingFlags.Instance);

        property.Should().NotBeNull();
        property!.PropertyType.IsGenericType.Should().BeTrue();
        property.PropertyType.GetGenericTypeDefinition().Should().Be(typeof(Microsoft.EntityFrameworkCore.DbSet<>));
        property.PropertyType.GetGenericArguments()[0].FullName.Should()
            .Be("KUKULCAN.SharedKernel.Auth.Entities.AuthIdentityAuditEventEntity");
    }

    [Test]
    public void UserAdministrationContract_ExposesTheFourApprovedLifecycleOperations()
    {
        var contract = AuthAssembly.GetType(
            "KUKULCAN.SharedKernel.Auth.Identity.IAuthUserAdministrationService")
            ?? AuthAssembly.GetType(
                "KUKULCAN.SharedKernel.Auth.Administration.IAuthUserAdministrationService");

        contract.Should().NotBeNull("account lifecycle operations must be exposed through an Auth contract");

        var methodNames = contract!.GetMethods().Select(method => method.Name).ToArray();
        methodNames.Should().Contain(new[]
        {
            "DeactivateAsync",
            "ReactivateAsync",
            "DeleteAsync",
            "RestoreAsync"
        });
    }

    private static void AssertProperty(Type type, string name, Type expectedType)
    {
        var property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        property.Should().NotBeNull($"the audit event contract requires {name}");
        property!.PropertyType.Should().Be(expectedType);
    }
}
