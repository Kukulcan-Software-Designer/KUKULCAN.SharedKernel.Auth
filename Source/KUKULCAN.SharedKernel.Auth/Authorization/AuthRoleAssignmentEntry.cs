namespace KUKULCAN.SharedKernel.Auth.Authorization;

/// <summary>Read model for a role assignment, including its immutable revocation history.</summary>
public sealed record AuthRoleAssignmentEntry(
    Guid AssignmentId,
    Guid UserId,
    Guid TenantId,
    Guid RoleId,
    string RoleCode,
    string RoleName,
    Guid ModuleId,
    string ModuleCode,
    Guid AssignedByActorId,
    DateTimeOffset AssignedAtUtc,
    string? AssignmentReason,
    DateTimeOffset? ExpiresAtUtc,
    Guid? RevokedByActorId,
    DateTimeOffset? RevokedAtUtc,
    string? RevocationReason);
