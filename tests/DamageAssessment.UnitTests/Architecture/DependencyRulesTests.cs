using System.Xml.Linq;

namespace DamageAssessment.UnitTests.Architecture;

/// <summary>
/// Enforces the dependency rules of docs/Plan.md by reading the .csproj files.
/// (Assembly references are not used: the compiler drops references that no code uses.)
/// </summary>
[TestFixture]
public class DependencyRulesTests
{
    private static readonly Dictionary<string, string[]> AllowedProjectReferences = new()
    {
        ["src/DamageAssessment.Domain"] = [],
        ["src/DamageAssessment.Application"] = ["DamageAssessment.Domain"],
        ["src/DamageAssessment.Infrastructure"] = ["DamageAssessment.Application", "DamageAssessment.Domain"],
        ["src/DamageAssessment.Api"] = ["DamageAssessment.Application", "DamageAssessment.Infrastructure"],
        ["tests/DamageAssessment.UnitTests"] = ["DamageAssessment.Domain", "DamageAssessment.Application"],
        ["tests/DamageAssessment.IntegrationTests"] = ["DamageAssessment.Api", "DamageAssessment.Infrastructure"],
    };

    // Plan.md "Deliberately NOT used".
    private static readonly string[] ForbiddenPackages =
        ["MediatR", "AutoMapper", "FluentValidation", "Serilog", "FluentAssertions", "Moq", "NSubstitute",
         "Swashbuckle.AspNetCore.SwaggerGen", "Swashbuckle.AspNetCore.Annotations", "Swashbuckle.AspNetCore.Newtonsoft"];

    [Test, Property("Rule", "NFR-10")]
    public void ProjectReferences_FollowCleanArchitectureRules()
    {
        foreach (var (project, allowed) in AllowedProjectReferences)
        {
            var references = ReadReferences(project, "ProjectReference")
                .Select(path => Path.GetFileNameWithoutExtension(path.Replace('\\', '/')))
                .ToArray();

            Assert.That(references, Is.SubsetOf(allowed), $"{project} references a project it must not depend on");
        }
    }

    [Test, Property("Rule", "NFR-10")]
    public void Domain_HasNoPackageReferences()
    {
        Assert.That(ReadReferences("src/DamageAssessment.Domain", "PackageReference"), Is.Empty);
    }

    [Test, Property("Rule", "NFR-10")]
    public void Application_DoesNotReferenceFrameworkOrPersistencePackages()
    {
        var packages = ReadReferences("src/DamageAssessment.Application", "PackageReference");

        Assert.That(packages, Has.None.Matches<string>(p =>
            p.Contains("EntityFrameworkCore") || p.Contains("AspNetCore") || p.Contains("Npgsql")));
    }

    [Test, Property("Rule", "NFR-09")]
    public void NoProject_UsesAForbiddenPackage()
    {
        foreach (var project in AllowedProjectReferences.Keys)
        {
            Assert.That(ReadReferences(project, "PackageReference"),
                Has.None.Matches<string>(p => ForbiddenPackages.Any(f => p.Contains(f, StringComparison.OrdinalIgnoreCase))),
                $"{project} uses a package the plan excludes");
        }
    }

    private static string[] ReadReferences(string projectDirectory, string element)
    {
        var name = Path.GetFileName(projectDirectory);
        var file = Path.Combine(RepositoryRoot(), projectDirectory, $"{name}.csproj");
        return XDocument.Load(file).Descendants(element)
            .Select(e => (string?)e.Attribute("Include") ?? string.Empty)
            .Where(include => include.Length > 0)
            .ToArray();
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "DamageAssessment.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("DamageAssessment.slnx not found above the test directory");
    }
}
