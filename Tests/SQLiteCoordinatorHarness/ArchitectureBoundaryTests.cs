using System.Xml.Linq;

internal static class ArchitectureBoundaryTests
{
    private static readonly string[] ForbiddenSourceTokens =
    [
        "using SQLite;",
        "using SQLiteNetExtensions",
        "using Microsoft.Maui",
        "using UltimateManager.Models",
        "using UltimateManager.Services",
        "using UltimateManager.Infrastructure",
        "UltimateManager.Infrastructure.",
        "SQLiteConnection",
        "SQLiteAsyncConnection",
        "[Table("
    ];

    public static Task DomainAndApplicationStayFrameworkIndependentAsync()
    {
        var root = FindRepositoryRoot();
        AssertProjectHasNoForbiddenPackages(
            Path.Combine(root, "src", "UltimateManager.Domain", "UltimateManager.Domain.csproj"),
            "Domain",
            []);
        AssertProjectHasNoForbiddenPackages(
            Path.Combine(root, "src", "UltimateManager.Application", "UltimateManager.Application.csproj"),
            "Application",
            ["UltimateManager.Domain.csproj"]);
        AssertInfrastructureProjectBoundary(root);
        AssertMauiCompositionBoundary(root);

        var viewModelFiles = EnumerateSourceFiles(Path.Combine(root, "ViewModels"));
        var viewModelViolations = FindSourceViolations(root, viewModelFiles,
            ["using UltimateManager.Infrastructure", "UltimateManager.Infrastructure.", "using SQLite;", "SQLiteConnection", "SQLiteAsyncConnection"]);

        var serviceFiles = EnumerateSourceFiles(Path.Combine(root, "Services"));
        var serviceViolations = FindSourceViolations(root, serviceFiles,
            ["using UltimateManager.Infrastructure", "UltimateManager.Infrastructure."]);

        // Views are presentation code too: they may call Application contracts,
        // but must never depend on Infrastructure or SQLite implementation details.
        var viewFiles = EnumerateSourceFiles(Path.Combine(root, "Views"));
        var viewViolations = FindSourceViolations(root, viewFiles,
            ["using UltimateManager.Infrastructure", "UltimateManager.Infrastructure.", "using SQLite;", "SQLiteConnection", "SQLiteAsyncConnection"]);

        var domainFiles = EnumerateSourceFiles(Path.Combine(root, "src", "UltimateManager.Domain"));
        var applicationFiles = EnumerateSourceFiles(Path.Combine(root, "src", "UltimateManager.Application"));
        var violations = FindSourceViolations(root, domainFiles.Concat(applicationFiles), ForbiddenSourceTokens);
        var infrastructureFiles = EnumerateSourceFiles(Path.Combine(root, "src", "UltimateManager.Infrastructure"));
        var infrastructureViolations = FindSourceViolations(
            root,
            infrastructureFiles,
            ["using Microsoft.Maui", "using UltimateManager.Models", "using UltimateManager.Services"]);

        if (violations.Length > 0 || infrastructureViolations.Length > 0 || viewModelViolations.Length > 0 || serviceViolations.Length > 0 || viewViolations.Length > 0)
        {
            throw new InvalidOperationException(
                "Architecture layers contain forbidden outward dependencies:" +
                Environment.NewLine + string.Join(Environment.NewLine, violations.Concat(infrastructureViolations).Concat(viewModelViolations).Concat(serviceViolations).Concat(viewViolations)));
        }

        return Task.CompletedTask;
    }


    private static string[] FindSourceViolations(
        string root,
        IEnumerable<string> paths,
        IReadOnlyCollection<string> forbiddenTokens) =>
        paths.SelectMany(path => File.ReadLines(path)
            .Select((line, index) => new { Path = path, Line = index + 1, Text = line.Trim() })
            .Where(item => !item.Text.StartsWith("//", StringComparison.Ordinal) &&
                           forbiddenTokens.Any(token => item.Text.Contains(token, StringComparison.Ordinal)))
            .Select(item => $"{Path.GetRelativePath(root, item.Path)}:{item.Line}: {item.Text}"))
            .ToArray();

    private static void AssertProjectHasNoForbiddenPackages(
        string projectPath,
        string layer,
        IReadOnlyCollection<string> allowedProjectReferenceSuffixes)
    {
        if (!File.Exists(projectPath))
            throw new FileNotFoundException($"Le projet {layer} est introuvable.", projectPath);

        var document = XDocument.Load(projectPath);
        var packageIds = document.Descendants("PackageReference")
            .Select(element => (string?)element.Attribute("Include") ?? string.Empty)
            .ToArray();

        var forbidden = packageIds.Where(id =>
            id.StartsWith("sqlite", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("Microsoft.Maui", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("CommunityToolkit.Maui", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (forbidden.Length > 0)
            throw new InvalidOperationException(
                $"{layer} references forbidden packages: {string.Join(", ", forbidden)}.");

        var projectReferences = document.Descendants("ProjectReference")
            .Select(element => (string?)element.Attribute("Include") ?? string.Empty)
            .ToArray();
        var unexpectedReferences = projectReferences
            .Where(reference => !allowedProjectReferenceSuffixes.Any(allowed =>
                reference.Replace('\\', '/').EndsWith(allowed, StringComparison.OrdinalIgnoreCase)))
            .ToArray();
        if (unexpectedReferences.Length > 0 || projectReferences.Length != allowedProjectReferenceSuffixes.Count)
            throw new InvalidOperationException(
                $"{layer} has an invalid project dependency graph: {string.Join(", ", projectReferences)}.");
    }



    private static void AssertMauiCompositionBoundary(string root)
    {
        var projectPath = Path.Combine(root, "UltimateManager.csproj");
        if (!File.Exists(projectPath))
            throw new FileNotFoundException("Le projet hôte MAUI est introuvable.", projectPath);

        var document = XDocument.Load(projectPath);
        var projectReferences = document.Descendants("ProjectReference")
            .Select(element => Path.GetFileName(((string?)element.Attribute("Include") ?? string.Empty).Replace('\\', '/')))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var expectedReferences = new[]
        {
            "UltimateManager.Application.csproj",
            "UltimateManager.Domain.csproj",
            "UltimateManager.Infrastructure.csproj"
        }.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();

        if (!projectReferences.SequenceEqual(expectedReferences, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"The MAUI composition root must reference only Domain, Application and Infrastructure. Found: {string.Join(", ", projectReferences)}.");
    }

    private static void AssertInfrastructureProjectBoundary(string root)
    {
        var projectPath = Path.Combine(root, "src", "UltimateManager.Infrastructure", "UltimateManager.Infrastructure.csproj");
        if (!File.Exists(projectPath))
            throw new FileNotFoundException("Le projet Infrastructure est introuvable.", projectPath);

        var document = XDocument.Load(projectPath);
        var projectReferences = document.Descendants("ProjectReference")
            .Select(element => Path.GetFileName(((string?)element.Attribute("Include") ?? string.Empty).Replace('\\', '/')))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var expectedReferences = new[]
        {
            "UltimateManager.Application.csproj",
            "UltimateManager.Domain.csproj"
        }.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();

        if (!projectReferences.SequenceEqual(expectedReferences, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"Infrastructure must reference only Application and Domain. Found: {string.Join(", ", projectReferences)}.");

        var packageIds = document.Descendants("PackageReference")
            .Select(element => (string?)element.Attribute("Include") ?? string.Empty)
            .ToArray();
        var forbiddenPackages = packageIds.Where(id =>
            id.StartsWith("Microsoft.Maui", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("CommunityToolkit.Maui", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("CommunityToolkit.Mvvm", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (forbiddenPackages.Length > 0)
            throw new InvalidOperationException(
                $"Infrastructure references presentation packages: {string.Join(", ", forbiddenPackages)}.");
    }

    private static IEnumerable<string> EnumerateSourceFiles(string directory) =>
        Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) &&
                           !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase));

    private static string FindRepositoryRoot()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var current = new DirectoryInfo(start);
            while (current is not null)
            {
                if (Directory.Exists(Path.Combine(current.FullName, "src", "UltimateManager.Domain")) &&
                    Directory.Exists(Path.Combine(current.FullName, "src", "UltimateManager.Application")))
                    return current.FullName;

                current = current.Parent;
            }
        }

        throw new DirectoryNotFoundException(
            "Impossible de localiser la racine du dépôt pour le test de frontières architecturales.");
    }
}
