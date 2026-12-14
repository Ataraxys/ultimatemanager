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
        "SQLiteConnection",
        "SQLiteAsyncConnection",
        "[Table("
    ];

    public static Task DomainAndApplicationStayFrameworkIndependentAsync()
    {
        var root = FindRepositoryRoot();
        AssertProjectHasNoForbiddenPackages(
            Path.Combine(root, "src", "UltimateManager.Domain", "UltimateManager.Domain.csproj"),
            "Domain");
        AssertProjectHasNoForbiddenPackages(
            Path.Combine(root, "src", "UltimateManager.Application", "UltimateManager.Application.csproj"),
            "Application");

        var domainFiles = EnumerateSourceFiles(Path.Combine(root, "src", "UltimateManager.Domain"));
        var applicationFiles = EnumerateSourceFiles(Path.Combine(root, "src", "UltimateManager.Application"));
        var violations = domainFiles.Concat(applicationFiles)
            .SelectMany(path => File.ReadLines(path)
                .Select((line, index) => new { Path = path, Line = index + 1, Text = line.Trim() })
                .Where(item => !item.Text.StartsWith("//", StringComparison.Ordinal) &&
                               ForbiddenSourceTokens.Any(token => item.Text.Contains(token, StringComparison.Ordinal)))
                .Select(item => $"{Path.GetRelativePath(root, item.Path)}:{item.Line}: {item.Text}"))
            .ToArray();

        if (violations.Length > 0)
        {
            throw new InvalidOperationException(
                "Domain/Application contain infrastructure or presentation dependencies:" +
                Environment.NewLine + string.Join(Environment.NewLine, violations));
        }

        return Task.CompletedTask;
    }

    private static void AssertProjectHasNoForbiddenPackages(string projectPath, string layer)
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
