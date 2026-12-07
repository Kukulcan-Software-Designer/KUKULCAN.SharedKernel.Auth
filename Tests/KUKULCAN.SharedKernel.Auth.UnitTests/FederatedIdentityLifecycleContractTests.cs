using System.Reflection;
using FluentAssertions;
using KUKULCAN.SharedKernel.Auth.Persistence;
using NUnit.Framework;

namespace KUKULCAN.SharedKernel.Auth.UnitTests;

[TestFixture]
public sealed class FederatedIdentityLifecycleContractTests
{
    private static readonly Assembly AuthAssembly = typeof(AuthDbContext).Assembly;

    [Test]
    public void FederatedIdentityOwnership_ExposesPermanentProviderSubjectOwnerContract()
    {
        var ownershipType = AuthAssembly.GetType(
            "KUKULCAN.SharedKernel.Auth.Entities.AuthFederatedIdentityEntity");
        ownershipType.Should().NotBeNull();
        AssertProperty(ownershipType!, "Provider", typeof(string));
        AssertProperty(ownershipType!, "Subject", typeof(string));
        AssertProperty(ownershipType!, "UserId", typeof(Guid));
    }

    [Test]
    public void FederatedIdentityLink_ExposesIndependentGuidBasedHistoryContract()
    {
        var linkType = AuthAssembly.GetType(
            "KUKULCAN.SharedKernel.Auth.Entities.AuthFederatedIdentityLinkEntity");
        linkType.Should().NotBeNull("every link period must be retained as an independent historical record");

        AssertProperty(linkType!, "LinkId", typeof(Guid));
        AssertProperty(linkType!, "Provider", typeof(string));
        AssertProperty(linkType!, "Subject", typeof(string));
        AssertProperty(linkType!, "LinkedAtUtc", typeof(DateTimeOffset));
        AssertProperty(linkType!, "UnlinkedAtUtc", typeof(DateTimeOffset?));
    }

    [Test]
    public void AuthDbContext_ExposesFederatedIdentityOwnershipAndLinkHistorySets()
    {
        AssertDbSet(typeof(AuthDbContext), "FederatedIdentities",
            "KUKULCAN.SharedKernel.Auth.Entities.AuthFederatedIdentityEntity");
        AssertDbSet(typeof(AuthDbContext), "FederatedIdentityLinks",
            "KUKULCAN.SharedKernel.Auth.Entities.AuthFederatedIdentityLinkEntity");
    }

    [Test]
    public void FederatedIdentityManagementContract_ExposesSecureLinkAndUnlinkOperations()
    {
        var contract = AuthAssembly.GetType(
            "KUKULCAN.SharedKernel.Auth.Authentication.Federated.IAuthFederatedIdentityManagementService");
        contract.Should().NotBeNull("linking and unlinking must be explicit Auth operations");
        contract!.IsInterface.Should().BeTrue();
        contract.GetMethods().Select(method => method.Name).Should()
            .Contain(new[] { "LinkAsync", "UnlinkAsync" });
    }

    private static void AssertProperty(Type type, string name, Type expectedType)
    {
        var property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        property.Should().NotBeNull($"the federated identity contract requires {name}");
        property!.PropertyType.Should().Be(expectedType);
    }

    private static void AssertDbSet(Type contextType, string propertyName, string entityName)
    {
        var property = contextType.GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
        property.Should().NotBeNull();
        property!.PropertyType.IsGenericType.Should().BeTrue();
        property.PropertyType.GetGenericTypeDefinition().Should().Be(typeof(Microsoft.EntityFrameworkCore.DbSet<>));
        property.PropertyType.GetGenericArguments()[0].FullName.Should().Be(entityName);
    }
}
