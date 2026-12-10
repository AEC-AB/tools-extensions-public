using System.IO.Compression;
using Nuke.Common;
using Nuke.Common.IO;
using Nuke.Common.Tools.DotNet;
using static Nuke.Common.Tools.DotNet.DotNetTasks;

// Packages extensions the way the Assistant app does when it publishes one:
// one 'dotnet publish' per host version, with Version and AssemblyName set,
// then a flat zip named {ProjectName}.{IntegrationVersion}.{Version}.zip.
// Zips go to artifacts/extensions/{Integration}/, because two integrations can have a project of the same name.
partial class Build
{
    // The Assistant app publishes Assistant extensions for this main version only.
    const string AssistantIntegrationVersion = "1";

    [Parameter("Version of the packaged extensions, for example 1.2.3. Default: the Version property of each project.")]
    public string? ExtensionVersion { get; }

    AbsolutePath ExtensionsDirectory => RootDirectory / "artifacts" / "extensions";
    AbsolutePath PublishDirectory => RootDirectory / "artifacts" / "publish";

    readonly List<PublishedExtension> _publishedExtensions = [];

    record PublishedExtension(string Integration, string Name, string IntegrationVersion, string Version, AbsolutePath Directory);

    // Depends on ComputeChangedProjects, not Compile: publish builds each configuration anyway,
    // with Version and AssemblyName set, and fails on compile errors.
    Target PublishExtensions => _ => _
        .DependsOn(ComputeChangedProjects)
        .OnlyWhenDynamic(() => _projectsToBuild.Count > 0)
        .Executes(() =>
        {
            if (!string.IsNullOrWhiteSpace(ExtensionVersion))
                Assert.True(Version.TryParse(ExtensionVersion.Trim(), out Version? _),
                    $"--extension-version '{ExtensionVersion}' is not a version. Use numbers separated by dots, for example 1.2.3.");

            ExtensionsDirectory.CreateOrCleanDirectory();
            PublishDirectory.CreateOrCleanDirectory();

            foreach (var project in _projectsToBuild)
            {
                var integration = GetIntegration(project);
                var name = Path.GetFileNameWithoutExtension(project);
                var version = string.IsNullOrWhiteSpace(ExtensionVersion)
                    ? LoadProject(project).GetPropertyValue("Version")
                    : ExtensionVersion.Trim();
                var targets = GetPublishTargets(project, integration).ToList();
                if (targets.Count == 0)
                {
                    Console.WriteLine($"No publish targets found for {integration}/{name}. Skipping.");
                    continue;
                }

                // Same rule as the app: a project with project references keeps its assembly name,
                // because a global AssemblyName would also rename the referenced projects.
                var renameAssembly = !File.ReadAllText(project).Contains("<ProjectReference");

                foreach (var (configuration, integrationVersion) in targets)
                {
                    var output = PublishDirectory / integration / name / integrationVersion;
                    Console.WriteLine($"Publishing {integration}/{name} {version} ({configuration})");
                    DotNetPublish(settings =>
                    {
                        settings = settings
                            .SetProject(project)
                            .SetConfiguration(configuration)
                            .SetOutput(output)
                            .SetProperty("Version", version);
                        return renameAssembly ? settings.SetProperty("AssemblyName", $"{name}.{version}") : settings;
                    });

                    _publishedExtensions.Add(new(integration, name, integrationVersion, version, output));
                }
            }
        });

    Target PackExtensions => _ => _
        .DependsOn(PublishExtensions)
        .OnlyWhenDynamic(() => _publishedExtensions.Count > 0)
        .Executes(() =>
        {
            foreach (var extension in _publishedExtensions)
            {
                var zipPath = ExtensionsDirectory / extension.Integration
                    / $"{extension.Name}.{extension.IntegrationVersion}.{extension.Version}.zip";
                zipPath.Parent.CreateDirectory();
                zipPath.DeleteFile();
                ZipFile.CreateFromDirectory(extension.Directory, zipPath, CompressionLevel.Optimal, includeBaseDirectory: false);
                Console.WriteLine($"Created {RootDirectory.GetRelativePathTo(zipPath)}");
            }
        });

    // Mirrors the Assistant app: Assistant extensions publish 'Release' for main version 1;
    // the other integrations publish each 'Release <host version>' configuration.
    IEnumerable<(string Configuration, string IntegrationVersion)> GetPublishTargets(string project, string integration)
    {
        var configurations = GetProjectConfigurations(project).ToList();
        if (integration.Equals("Assistant", StringComparison.OrdinalIgnoreCase))
        {
            if (configurations.Contains("Release", StringComparer.OrdinalIgnoreCase))
                yield return ("Release", AssistantIntegrationVersion);
            yield break;
        }

        foreach (var configuration in configurations)
        {
            var parts = configuration.Split(' ', 2, StringSplitOptions.TrimEntries);
            if (parts.Length == 2 && parts[0].Equals("Release", StringComparison.OrdinalIgnoreCase) && parts[1].Length > 0)
                yield return (configuration, parts[1]);
        }
    }

    // The integration is the first folder under src, for example src/Revit/dotnet/... gives Revit.
    string GetIntegration(string project) =>
        NormalizePath(Path.GetRelativePath(RootDirectory / "src", project)).Split('/')[0];
}
