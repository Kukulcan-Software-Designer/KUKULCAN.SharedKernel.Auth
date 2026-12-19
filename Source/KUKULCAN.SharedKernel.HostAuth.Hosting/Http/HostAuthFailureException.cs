namespace KUKULCAN.SharedKernel.HostAuth.Hosting.Http;

/// <summary>Identifies a controlled failure that can be safely represented in an HTTP response.</summary>
public enum HostAuthFailureKind
{
    /// <summary>Credentials could not be validated.</summary>
    InvalidCredentials,
    /// <summary>The authenticated HUMAN identity is invalid for the selected tenant.</summary>
    InvalidContext,
    /// <summary>The identity is valid but lacks the required permission.</summary>
    Forbidden,
    /// <summary>A required Auth or security dependency is unavailable.</summary>
    DependencyUnavailable,
    /// <summary>The request representation is invalid.</summary>
    InvalidRequest
}

/// <summary>
/// Represents a controlled HostAuth failure. The exception message and inner exception are
/// diagnostic-only and are never copied into a public HTTP response.
/// </summary>
public sealed class HostAuthFailureException : Exception
{
    /// <summary>Creates a controlled failure with an internal diagnostic message.</summary>
    public HostAuthFailureException(
        HostAuthFailureKind kind,
        string message,
        Exception? innerException = null)
        : base(message, innerException)
    {
        Kind = kind;
    }

    /// <summary>Gets the controlled failure classification.</summary>
    public HostAuthFailureKind Kind { get; }
}
