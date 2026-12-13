namespace DamageAssessment.Application.AssessmentRequests.Lifecycle;

/// <summary>
/// Reads the request body on demand, or returns null when it exceeds the size limit. Passed to the change handlers so the body
/// is read only after authentication, the tenant-scoped lookup and the preconditions (BL-89, section 10.1).
/// </summary>
public delegate Task<byte[]?> BodyReader(CancellationToken cancellationToken);
