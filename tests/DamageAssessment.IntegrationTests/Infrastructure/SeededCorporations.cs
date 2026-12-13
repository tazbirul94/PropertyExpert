namespace DamageAssessment.IntegrationTests;

/// <summary>Ids and development API keys of the seeded corporations (migration `InitialCreate`).</summary>
internal static class SeededCorporations
{
    public static readonly Guid A = Guid.Parse("a0000000-0000-0000-0000-00000000000a");
    public static readonly Guid B = Guid.Parse("b0000000-0000-0000-0000-00000000000b");

    public const string ApiKeyA = "dev-key-corporation-a";
    public const string ApiKeyB = "dev-key-corporation-b";
}
