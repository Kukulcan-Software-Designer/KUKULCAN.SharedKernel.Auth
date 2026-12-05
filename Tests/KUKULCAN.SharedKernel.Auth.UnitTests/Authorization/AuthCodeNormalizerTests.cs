using FluentAssertions;
using KUKULCAN.SharedKernel.Auth.Authorization;
using NUnit.Framework;

namespace KUKULCAN.SharedKernel.Auth.UnitTests.Authorization;

[TestFixture]
public sealed class AuthCodeNormalizerTests
{
    [TestCase("example", "EXAMPLE")]
    [TestCase("Example.Business.Read", "EXAMPLE.BUSINESS.READ")]
    [TestCase("example_business", "EXAMPLE_BUSINESS")]
    [TestCase("example.business_read", "EXAMPLE.BUSINESS_READ")]
    [TestCase("AUTH.ROLE_ASSIGNMENT", "AUTH.ROLE_ASSIGNMENT")]
    public void Normalize_WithAllowedAsciiCharacters_ReturnsCanonicalUppercaseCode(
        string suppliedCode,
        string expectedCode)
    {
        AuthCodeNormalizer.Normalize(suppliedCode).Should().Be(expectedCode);
    }

    [TestCase("")]
    [TestCase(" ")]
    [TestCase("EXAMPLE BUSINESS")]
    [TestCase("EXAMPLE-BUSINESS")]
    [TestCase("EXAMPLE1")]
    [TestCase("GESTIÓN")]
    [TestCase("EXÄMPLE")]
    [TestCase("EXAMPLE/READ")]
    [TestCase("EXAMPLE..BUSINESS")]
    [TestCase("EXAMPLE__BUSINESS")]
    [TestCase("EXAMPLE._BUSINESS")]
    [TestCase(".EXAMPLE")]
    [TestCase("EXAMPLE.")]
    [TestCase("_EXAMPLE")]
    [TestCase("EXAMPLE_")]
    public void Normalize_WithInvalidCode_ThrowsArgumentException(string suppliedCode)
    {
        Action act = () => AuthCodeNormalizer.Normalize(suppliedCode);

        act.Should().Throw<ArgumentException>();
    }

    [Test]
    public void Normalize_WhenCodeExceeds128Characters_ThrowsArgumentException()
    {
        var suppliedCode = new string('A', 129);

        Action act = () => AuthCodeNormalizer.Normalize(suppliedCode);

        act.Should().Throw<ArgumentException>();
    }

    [Test]
    public void Normalize_WhenCodeIsNull_ThrowsArgumentNullException()
    {
        Action act = () => AuthCodeNormalizer.Normalize(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
