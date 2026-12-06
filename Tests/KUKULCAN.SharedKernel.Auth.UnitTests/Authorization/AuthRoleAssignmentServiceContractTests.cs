using System.Reflection;
using FluentAssertions;
using NUnit.Framework;

namespace KUKULCAN.SharedKernel.Auth.UnitTests.Authorization;

[TestFixture]
public sealed class AuthRoleAssignmentServiceContractTests
{
    private const string Namespace = "KUKULCAN.SharedKernel.Auth.Authorization";

    [Test]
    public void RoleAssignmentService_ExposesTenantScopedAssignmentHistoryReadOperation()
    {
        var assembly = Assembly.Load("KUKULCAN.SharedKernel.Auth");
        var serviceInterface = assembly.GetType($"{Namespace}.IAuthRoleAssignmentService");
        var entryType = assembly.GetType($"{Namespace}.AuthRoleAssignmentEntry");

        serviceInterface.Should().NotBeNull();
        entryType.Should().NotBeNull();

        var read = serviceInterface!.GetMethod("GetAssignmentsAsync");

        read.Should().NotBeNull();
        read!.ReturnType.Should().Be(typeof(Task<>).MakeGenericType(typeof(IReadOnlyList<>).MakeGenericType(entryType)));
        read.GetParameters().Select(parameter => parameter.Name)
            .Should().Equal("userId", "cancellationToken");
    }

    [Test]
    public void RoleAssignmentService_ExposesGrantAndRevokeOperationsWithoutCallerSuppliedActorId()
    {
        var assembly = Assembly.Load("KUKULCAN.SharedKernel.Auth");
        var serviceInterface = assembly.GetType($"{Namespace}.IAuthRoleAssignmentService");
        var actorContext = assembly.GetType($"{Namespace}.IAuthActorContext");

        serviceInterface.Should().NotBeNull();
        actorContext.Should().NotBeNull();
        serviceInterface!.IsInterface.Should().BeTrue();
        actorContext!.IsInterface.Should().BeTrue();

        var assign = serviceInterface.GetMethod("AssignRoleAsync");
        var revoke = serviceInterface.GetMethod("RevokeRoleAsync");

        assign.Should().NotBeNull();
        revoke.Should().NotBeNull();
        assign!.ReturnType.Should().Be(typeof(Task<Guid>));
        revoke!.ReturnType.Should().Be(typeof(Task));

        assign.GetParameters().Select(parameter => parameter.Name)
            .Should().Equal("userId", "tenantId", "roleId", "expiresAtUtc", "reason", "cancellationToken");
        revoke.GetParameters().Select(parameter => parameter.Name)
            .Should().Equal("assignmentId", "reason", "cancellationToken");

        actorContext.GetProperty("ActorId").Should().NotBeNull();
    }
}
