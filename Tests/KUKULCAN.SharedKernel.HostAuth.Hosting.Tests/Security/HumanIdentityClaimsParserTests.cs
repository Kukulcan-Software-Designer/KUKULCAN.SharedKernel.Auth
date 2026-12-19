using System.Security.Claims;
using KUKULCAN.SharedKernel.HostAuth.Hosting.Security;

namespace KUKULCAN.SharedKernel.HostAuth.Hosting.Tests.Security;

[TestFixture]
public sealed class HumanIdentityClaimsParserTests
{
    private static readonly Guid UserId = Guid.Parse("a0eebc99-9c0b-4ef8-bb6d-6bb9bd380a11");
    private static readonly Guid TenantId = Guid.Parse("d8d1b4e1-4e39-4a43-92a1-6f9c2c1e1001");
    private static readonly Guid ConflictingUserId = Guid.Parse("b1eebc99-9c0b-4ef8-bb6d-6bb9bd380a12");
    private static readonly Guid ConflictingTenantId = Guid.Parse("e9d1b4e1-4e39-4a43-92a1-6f9c2c1e1002");

    [Test]
    public void Parse_must_return_user_and_tenant_from_one_canonical_claim_each()
    {
        var principal = CreatePrincipal(
            new Claim("sub", UserId.ToString("D")),
            new Claim("tenant_id", TenantId.ToString("D")));

        var result = HumanIdentityClaimsParser.TryParse(principal, out var identity);

        result.Should().BeTrue();
        identity.Should().Be(new HumanIdentityClaims(UserId, TenantId));
        identity!.ActorId.Should().Be(UserId);
    }

    [Test]
    public void Parse_must_reject_a_missing_subject_claim()
    {
        var principal = CreatePrincipal(new Claim("tenant_id", TenantId.ToString("D")));

        HumanIdentityClaimsParser.TryParse(principal, out var identity).Should().BeFalse();
        identity.Should().BeNull();
    }

    [Test]
    public void Parse_must_reject_a_missing_tenant_claim()
    {
        var principal = CreatePrincipal(new Claim("sub", UserId.ToString("D")));

        HumanIdentityClaimsParser.TryParse(principal, out var identity).Should().BeFalse();
        identity.Should().BeNull();
    }

    [TestCase("")]
    [TestCase("not-a-guid")]
    [TestCase("a0eebc999c0b4ef8bb6d6bb9bd380a11")]
    [TestCase("A0EEBC99-9C0B-4EF8-BB6D-6BB9BD380A11")]
    [TestCase(" a0eebc99-9c0b-4ef8-bb6d-6bb9bd380a11")]
    public void Parse_must_reject_a_malformed_or_noncanonical_subject(string value)
    {
        var principal = CreatePrincipal(
            new Claim("sub", value),
            new Claim("tenant_id", TenantId.ToString("D")));

        HumanIdentityClaimsParser.TryParse(principal, out var identity).Should().BeFalse();
        identity.Should().BeNull();
    }

    [TestCase("")]
    [TestCase("not-a-guid")]
    [TestCase("d8d1b4e14e394a4392a16f9c2c1e1001")]
    [TestCase("D8D1B4E1-4E39-4A43-92A1-6F9C2C1E1001")]
    [TestCase(" d8d1b4e1-4e39-4a43-92a1-6f9c2c1e1001")]
    public void Parse_must_reject_a_malformed_or_noncanonical_tenant(string value)
    {
        var principal = CreatePrincipal(
            new Claim("sub", UserId.ToString("D")),
            new Claim("tenant_id", value));

        HumanIdentityClaimsParser.TryParse(principal, out var identity).Should().BeFalse();
        identity.Should().BeNull();
    }

    [Test]
    public void Parse_must_reject_an_empty_subject_guid()
    {
        var principal = CreatePrincipal(
            new Claim("sub", Guid.Empty.ToString("D")),
            new Claim("tenant_id", TenantId.ToString("D")));

        HumanIdentityClaimsParser.TryParse(principal, out var identity).Should().BeFalse();
        identity.Should().BeNull();
    }

    [Test]
    public void Parse_must_reject_an_empty_tenant_guid()
    {
        var principal = CreatePrincipal(
            new Claim("sub", UserId.ToString("D")),
            new Claim("tenant_id", Guid.Empty.ToString("D")));

        HumanIdentityClaimsParser.TryParse(principal, out var identity).Should().BeFalse();
        identity.Should().BeNull();
    }

    [Test]
    public void Parse_must_reject_duplicate_subject_claims_even_when_values_match()
    {
        var principal = CreatePrincipal(
            new Claim("sub", UserId.ToString("D")),
            new Claim("sub", UserId.ToString("D")),
            new Claim("tenant_id", TenantId.ToString("D")));

        HumanIdentityClaimsParser.TryParse(principal, out var identity).Should().BeFalse();
        identity.Should().BeNull();
    }

    [Test]
    public void Parse_must_reject_conflicting_subject_claims()
    {
        var principal = CreatePrincipal(
            new Claim("sub", UserId.ToString("D")),
            new Claim("sub", ConflictingUserId.ToString("D")),
            new Claim("tenant_id", TenantId.ToString("D")));

        HumanIdentityClaimsParser.TryParse(principal, out var identity).Should().BeFalse();
        identity.Should().BeNull();
    }

    [Test]
    public void Parse_must_reject_duplicate_tenant_claims_even_when_values_match()
    {
        var principal = CreatePrincipal(
            new Claim("sub", UserId.ToString("D")),
            new Claim("tenant_id", TenantId.ToString("D")),
            new Claim("tenant_id", TenantId.ToString("D")));

        HumanIdentityClaimsParser.TryParse(principal, out var identity).Should().BeFalse();
        identity.Should().BeNull();
    }

    [Test]
    public void Parse_must_reject_conflicting_tenant_claims()
    {
        var principal = CreatePrincipal(
            new Claim("sub", UserId.ToString("D")),
            new Claim("tenant_id", TenantId.ToString("D")),
            new Claim("tenant_id", ConflictingTenantId.ToString("D")));

        HumanIdentityClaimsParser.TryParse(principal, out var identity).Should().BeFalse();
        identity.Should().BeNull();
    }

    [Test]
    public void Parse_must_not_use_client_actor_or_authorization_claims_as_identity_or_permissions()
    {
        var principal = CreatePrincipal(
            new Claim("sub", UserId.ToString("D")),
            new Claim("tenant_id", TenantId.ToString("D")),
            new Claim("actor_type", "SERVICE"),
            new Claim("actor_id", Guid.NewGuid().ToString("D")),
            new Claim("role", "Administrators"),
            new Claim("permission", "*"));

        var result = HumanIdentityClaimsParser.TryParse(principal, out var identity);

        result.Should().BeTrue();
        identity.Should().Be(new HumanIdentityClaims(UserId, TenantId));
        identity!.ActorId.Should().Be(UserId);
    }

    [Test]
    public void Parse_must_count_claims_across_all_principal_identities()
    {
        var principal = new ClaimsPrincipal(
        [
            new ClaimsIdentity([new Claim("sub", UserId.ToString("D"))]),
            new ClaimsIdentity([
                new Claim("sub", UserId.ToString("D")),
                new Claim("tenant_id", TenantId.ToString("D"))
            ])
        ]);

        HumanIdentityClaimsParser.TryParse(principal, out var identity).Should().BeFalse();
        identity.Should().BeNull();
    }

    [Test]
    public void Parse_must_reject_well_formed_claims_from_an_unauthenticated_identity()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("sub", UserId.ToString("D")),
            new Claim("tenant_id", TenantId.ToString("D"))
        ]));

        HumanIdentityClaimsParser.TryParse(principal, out var identity).Should().BeFalse();
        identity.Should().BeNull();
    }

    [Test]
    public void Parse_must_not_combine_authenticated_and_unauthenticated_identity_claims()
    {
        var principal = new ClaimsPrincipal(
        [
            new ClaimsIdentity(
                [new Claim("sub", UserId.ToString("D"))],
                authenticationType: "Bearer"),
            new ClaimsIdentity(
                [new Claim("tenant_id", TenantId.ToString("D"))])
        ]);

        HumanIdentityClaimsParser.TryParse(principal, out var identity).Should().BeFalse();
        identity.Should().BeNull();
    }

    [Test]
    public void Parse_must_reject_multiple_authenticated_identities()
    {
        var principal = new ClaimsPrincipal(
        [
            new ClaimsIdentity(
                [
                    new Claim("sub", UserId.ToString("D")),
                    new Claim("tenant_id", TenantId.ToString("D"))
                ],
                authenticationType: "Bearer"),
            new ClaimsIdentity(
                [
                    new Claim("sub", ConflictingUserId.ToString("D")),
                    new Claim("tenant_id", ConflictingTenantId.ToString("D"))
                ],
                authenticationType: "Bearer")
        ]);

        HumanIdentityClaimsParser.TryParse(principal, out var identity).Should().BeFalse();
        identity.Should().BeNull();
    }

    [Test]
    public void Parse_must_reject_a_null_principal()
    {
        HumanIdentityClaimsParser.TryParse(null, out var identity).Should().BeFalse();
        identity.Should().BeNull();
    }

    private static ClaimsPrincipal CreatePrincipal(params Claim[] claims) =>
        new(new ClaimsIdentity(claims, authenticationType: "Bearer"));
}
