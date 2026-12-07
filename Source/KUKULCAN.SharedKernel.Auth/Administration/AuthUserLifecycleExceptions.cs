namespace KUKULCAN.SharedKernel.Auth.Administration;

/// <summary>Indicates that a requested account lifecycle transition is invalid for its current state.</summary>
public sealed class AuthUserLifecycleConflictException(string message) : InvalidOperationException(message);

/// <summary>Indicates that the requested HUMAN account does not exist.</summary>
public sealed class AuthUserLifecycleUnavailableException()
    : InvalidOperationException("The requested account is unavailable.");
