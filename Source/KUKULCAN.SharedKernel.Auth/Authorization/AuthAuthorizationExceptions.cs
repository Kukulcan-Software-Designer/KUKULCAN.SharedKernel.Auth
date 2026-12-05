namespace KUKULCAN.SharedKernel.Auth.Authorization;

/// <summary>Base exception for rejected RBAC administration operations.</summary>
public abstract class AuthAuthorizationException(string message) : Exception(message)
{
}

/// <summary>Indicates that the requested tenant differs from the authenticated tenant context.</summary>
public sealed class AuthTenantContextMismatchException()
    : AuthAuthorizationException("The requested tenant does not match the authenticated tenant context.")
{
}

/// <summary>Indicates that the current audit actor is missing, inactive, or not usable for the operation.</summary>
public sealed class AuthActorUnavailableException()
    : AuthAuthorizationException("The current audit actor is unavailable or cannot perform this operation.")
{
}

/// <summary>Indicates that the actor lacks the required administrative or delegation permission.</summary>
public sealed class AuthAuthorizationDeniedException(string message)
    : AuthAuthorizationException(message)
{
}

/// <summary>Indicates that a user does not belong to the requested tenant.</summary>
public sealed class AuthTenantMembershipException()
    : AuthAuthorizationException("The user does not have an active membership in the requested tenant.")
{
}

/// <summary>Indicates that the requested role is missing or inactive.</summary>
public sealed class AuthRoleUnavailableException()
    : AuthAuthorizationException("The requested role or its module is missing or inactive.")
{
}

/// <summary>Indicates that an assignment does not exist in the current tenant.</summary>
public sealed class AuthRoleAssignmentUnavailableException()
    : AuthAuthorizationException("The role assignment does not exist in the current tenant.")
{
}

/// <summary>Indicates that an assignment has already been revoked.</summary>
public sealed class AuthRoleAssignmentAlreadyRevokedException()
    : AuthAuthorizationException("The role assignment has already been revoked.")
{
}

/// <summary>Indicates that a requested module, permission, or role does not exist.</summary>
public sealed class AuthCatalogItemUnavailableException(string itemType)
    : AuthAuthorizationException($"The requested catalog item '{itemType}' does not exist.")
{
}

/// <summary>Indicates that a permission and role cannot be related because they belong to different modules.</summary>
public sealed class AuthCatalogModuleMismatchException()
    : AuthAuthorizationException("A role can only contain permissions from its own module.")
{
}

/// <summary>Indicates that the requested role-permission relationship already exists.</summary>
public sealed class AuthCatalogRelationshipAlreadyExistsException()
    : AuthAuthorizationException("The role already contains the requested permission.")
{
}

/// <summary>Indicates that the requested role-permission relationship does not exist.</summary>
public sealed class AuthCatalogRelationshipUnavailableException()
    : AuthAuthorizationException("The requested role-permission relationship does not exist.")
{
}
