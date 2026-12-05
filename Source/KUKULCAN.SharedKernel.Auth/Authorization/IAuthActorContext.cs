namespace KUKULCAN.SharedKernel.Auth.Authorization;

/// <summary>Exposes the audit actor resolved by trusted host authentication infrastructure.</summary>
/// <remarks>
/// The host must populate this context from an authenticated human or service identity.
/// Actor identifiers must never be copied directly from untrusted request data.
/// </remarks>
public interface IAuthActorContext
{
    /// <summary>Gets the persisted actor identifier for the current operation.</summary>
    Guid ActorId { get; }
}
