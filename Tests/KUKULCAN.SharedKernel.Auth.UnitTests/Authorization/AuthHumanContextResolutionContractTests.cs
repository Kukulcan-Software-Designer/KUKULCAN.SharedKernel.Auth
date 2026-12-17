using KUKULCAN.SharedKernel.Auth.Authorization;
using NUnit.Framework;
using System.Reflection;

namespace KUKULCAN.SharedKernel.Auth.UnitTests.Authorization;

[TestFixture]
public sealed class AuthHumanContextResolutionContractTests
{
    [Test]
    public void AuthorizationService_ExposesIndependentHumanContextValidationContract()
    {
        var method = typeof(IAuthAuthorizationService).GetMethod(
            "IsHumanContextValidAsync",
            BindingFlags.Public | BindingFlags.Instance,
            binder: null,
            types: [typeof(Guid), typeof(Guid), typeof(CancellationToken)],
            modifiers: null);

        Assert.That(method, Is.Not.Null,
            "Auth must expose HUMAN context validation independently from module and permission authorization.");
        Assert.That(method!.ReturnType, Is.EqualTo(typeof(Task<bool>)));
    }
}
