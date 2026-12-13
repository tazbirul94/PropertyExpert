namespace DamageAssessment.IntegrationTests;

/// <summary>One log line as seen by the test logger, with the scopes active when it was written.</summary>
public sealed record CapturedLogEntry(string Category, LogLevel Level, string Message, IReadOnlyList<object?> Scopes);
