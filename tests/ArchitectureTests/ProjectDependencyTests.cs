using System.Xml.Linq;
using Xunit;

namespace SoloMate.ArchitectureTests;

public sealed class ProjectDependencyTests
{
    [Fact]
    public void ModuleProjects_DoNotReferenceOtherModules()
    {
        string repositoryRoot = FindRepositoryRoot();
        string modulesRoot = Path.Combine(repositoryRoot, "src", "Modules");
        var violations = new List<string>();

        foreach (string projectPath in Directory.EnumerateFiles(modulesRoot, "*.csproj", SearchOption.AllDirectories))
        {
            string sourceModule = GetModuleName(modulesRoot, projectPath);
            foreach (string reference in GetProjectReferences(projectPath))
            {
                string fullReference = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(projectPath)!, reference));
                if (!fullReference.StartsWith(modulesRoot, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string targetModule = GetModuleName(modulesRoot, fullReference);
                if (!string.Equals(sourceModule, targetModule, StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"{projectPath} -> {fullReference}");
                }
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void DomainProjects_ReferenceOnlyDomainBuildingBlock()
    {
        string repositoryRoot = FindRepositoryRoot();
        string modulesRoot = Path.Combine(repositoryRoot, "src", "Modules");
        var violations = new List<string>();

        foreach (string projectPath in Directory.EnumerateFiles(modulesRoot, "*.Domain.csproj", SearchOption.AllDirectories))
        {
            foreach (string reference in GetProjectReferences(projectPath))
            {
                if (!reference.EndsWith("SoloMate.BuildingBlocks.Domain.csproj", StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"{projectPath} -> {reference}");
                }
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void ApplicationProjects_DoNotReferenceInfrastructureOrPresentation()
    {
        string repositoryRoot = FindRepositoryRoot();
        string modulesRoot = Path.Combine(repositoryRoot, "src", "Modules");
        var violations = Directory.EnumerateFiles(modulesRoot, "*.Application.csproj", SearchOption.AllDirectories)
            .SelectMany(project => GetProjectReferences(project)
                .Where(reference => reference.Contains("Infrastructure", StringComparison.OrdinalIgnoreCase) ||
                                    reference.Contains("Presentation", StringComparison.OrdinalIgnoreCase))
                .Select(reference => $"{project} -> {reference}"))
            .ToArray();

        Assert.Empty(violations);
    }

    private static IEnumerable<string> GetProjectReferences(string projectPath) =>
        XDocument.Load(projectPath)
            .Descendants("ProjectReference")
            .Select(element => element.Attribute("Include")?.Value)
            .OfType<string>();

    private static string GetModuleName(string modulesRoot, string projectPath) =>
        Path.GetRelativePath(modulesRoot, projectPath).Split(Path.DirectorySeparatorChar)[0];

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "SoloMate-Backend.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new DirectoryNotFoundException("Could not locate the SoloMate repository root.");
    }
}
