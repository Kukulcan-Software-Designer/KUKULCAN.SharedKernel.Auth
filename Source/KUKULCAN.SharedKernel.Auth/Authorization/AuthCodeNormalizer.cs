using System.Text.RegularExpressions;

namespace KUKULCAN.SharedKernel.Auth.Authorization;

/// <summary>Normalizes and validates module, permission, and role codes.</summary>
public static class AuthCodeNormalizer
{
    private const int MaximumLength = 128;

    private static readonly Regex CanonicalCodePattern = new(
        @"^[A-Z]+(?:_[A-Z]+)*(?:\.[A-Z]+(?:_[A-Z]+)*)*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>Validates a code and returns its canonical uppercase ASCII representation.</summary>
    /// <param name="code">The supplied module, permission, or role code.</param>
    /// <returns>The canonical uppercase code.</returns>
    /// <exception cref="ArgumentNullException">The code is null.</exception>
    /// <exception cref="ArgumentException">The code is empty, too long, or has an invalid format.</exception>
    public static string Normalize(string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        if (code.Length is 0 or > MaximumLength)
        {
            throw new ArgumentException(
                $"A code must contain between 1 and {MaximumLength} characters.",
                nameof(code));
        }

        if (code.Any(character =>
                !((character is >= 'A' and <= 'Z')
                  || (character is >= 'a' and <= 'z')
                  || character is '.' or '_')))
        {
            throw new ArgumentException(
                "A code may contain only ASCII letters, periods, and underscores.",
                nameof(code));
        }

        var canonicalCode = code.ToUpperInvariant();

        if (!CanonicalCodePattern.IsMatch(canonicalCode))
        {
            throw new ArgumentException(
                "A code must contain letter-led segments separated by single periods; " +
                "underscores may separate words inside each segment.",
                nameof(code));
        }

        return canonicalCode;
    }
}
