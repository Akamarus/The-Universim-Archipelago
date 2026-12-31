using System.Xml.Linq;

namespace TheUniversim.Archipelago.Core.Tests;

public sealed class ArchitectureTests
{
    private static readonly string[] ForbiddenDependencyFragments =
    {
        "BepInEx",
        "Harmony",
        "0Harmony",
        "Unity",
        "Assembly-CSharp",
        "Archipelago.MultiClient.Net",
    };

    [Fact]
    public void Core_project_has_no_loader_game_or_network_client_dependencies()
    {
        string clientRoot = FindClientRoot();
        string coreProject = Path.Combine(
            clientRoot,
            "src",
            "TheUniversim.Archipelago.Core",
            "TheUniversim.Archipelago.Core.csproj");

        XDocument project = XDocument.Load(coreProject);
        string[] dependencies = project
            .Descendants()
            .Where(element =>
                element.Name.LocalName is "PackageReference" or "Reference" or "ProjectReference")
            .Select(element => (string?)element.Attribute("Include"))
            .Where(include => !string.IsNullOrWhiteSpace(include))
            .Select(include => Path.GetFileNameWithoutExtension(include!))
            .ToArray();

        string[] forbidden = dependencies
            .Where(dependency => ForbiddenDependencyFragments.Any(fragment =>
                dependency.Contains(fragment, StringComparison.OrdinalIgnoreCase)))
            .ToArray();

        Assert.True(
            forbidden.Length == 0,
            $"Core must remain portable and deterministic. Forbidden dependencies: {string.Join(", ", forbidden)}");
    }

    private static string FindClientRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Directory.Build.props")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find the client source root.");
    }
}
