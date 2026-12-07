using System.Reflection;
using FluentAssertions;
using KUKULCAN.SharedKernel.Auth.Authentication.Local;
using KUKULCAN.SharedKernel.Auth.Entities;
using NUnit.Framework;

namespace KUKULCAN.SharedKernel.Auth.UnitTests;

[TestFixture]
public sealed class IdentityEntityContractTests
{
    [Test]
    public void AuthUserEntity_ExposesIndependentActivationAndOptionalLocalPassword()
    {
        var userType = typeof(AuthUserEntity);
        var actorType = typeof(AuthActorEntity);

        var userIsActive = userType.GetProperty("IsActive", BindingFlags.Public | BindingFlags.Instance);
        userIsActive.Should().NotBeNull();
        userIsActive!.PropertyType.Should().Be(typeof(bool));

        var actorIsActive = actorType.GetProperty("IsActive", BindingFlags.Public | BindingFlags.Instance);
        actorIsActive.Should().NotBeNull();
        actorIsActive!.PropertyType.Should().Be(typeof(bool));

        var passwordHash = userType.GetProperty("PasswordHash", BindingFlags.Public | BindingFlags.Instance);
        passwordHash.Should().NotBeNull();
        passwordHash!.PropertyType.Should().Be(typeof(string));
        new NullabilityInfoContext().Create(passwordHash).WriteState.Should().Be(NullabilityState.Nullable);

        var deletedAtUtc = userType.GetProperty("DeletedAtUtc", BindingFlags.Public | BindingFlags.Instance);
        deletedAtUtc.Should().NotBeNull();
        deletedAtUtc!.PropertyType.Should().Be(typeof(DateTimeOffset?));
    }

    [Test]
    public void LocalUser_ExposesAccountDeletionAndIndependentActorState()
    {
        var userType = typeof(LocalUser);

        userType.GetProperty("IsActive").Should().NotBeNull();
        userType.GetProperty("DeletedAtUtc").Should().NotBeNull();
        userType.GetProperty("IsActorActive").Should().NotBeNull();
    }

    [Test]
    public void AuthUserEntity_NewInstancesAreActiveAndNotDeleted()
    {
        var userType = typeof(AuthUserEntity);
        var user = new AuthUserEntity();

        var isActive = userType.GetProperty("IsActive");
        isActive.Should().NotBeNull();
        isActive!.GetValue(user).Should().Be(true);

        var deletedAtUtc = userType.GetProperty("DeletedAtUtc");
        deletedAtUtc.Should().NotBeNull();
        deletedAtUtc!.GetValue(user).Should().BeNull();
    }
}
