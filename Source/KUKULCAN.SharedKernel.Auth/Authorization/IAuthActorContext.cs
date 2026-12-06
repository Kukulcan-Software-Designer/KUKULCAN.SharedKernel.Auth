namespace KUKULCAN.SharedKernel.Auth.Authorization;

/// <summary>Exposes the audit actor resolved by trusted host authentication infrastructure.</summary>
/// <remarks>
/// The host must populate this context from a trusted authenticated identity.
/// For the HUMAN profile, <see cref="ActorId"/> is the authenticated <c>UserId</c> and
/// therefore must equal the persisted HUMAN actor's <c>ActorId</c>. Service identities
/// use their separately persisted SERVICE actor identifier. Actor identifiers must never
/// be copied directly from untrusted request data.
/// </remarks>
public interface IAuthActorContext
{
    /// <summary>Gets the trusted actor identifier; for HUMAN identities this is the UserId.</summary>
    Guid ActorId { get; }
}
