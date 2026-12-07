namespace KUKULCAN.SharedKernel.Auth.Administration;

/// <summary>Defines authorized lifecycle operations for HUMAN accounts.</summary>
public interface IAuthUserAdministrationService
{
    /// <summary>Disables an active HUMAN account without deleting its history.</summary>
    Task DeactivateAsync(Guid userId, string? reason = null, CancellationToken cancellationToken = default);
    /// <summary>Re-enables a non-deleted HUMAN account.</summary>
    Task ReactivateAsync(Guid userId, string? reason = null, CancellationToken cancellationToken = default);
    /// <summary>Logically deletes a HUMAN account while retaining all related history.</summary>
    Task DeleteAsync(Guid userId, string? reason = null, CancellationToken cancellationToken = default);
    /// <summary>Restores a logically deleted account in a disabled state.</summary>
    Task RestoreAsync(Guid userId, string? reason = null, CancellationToken cancellationToken = default);
}
