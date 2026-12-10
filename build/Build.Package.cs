using System.Diagnostics;
using System.IO.Compression;
using Nuke.Common;
using Nuke.Common.IO;
using Nuke.Common.Tools.DotNet;
using static Nuke.Common.Tools.DotNet.DotNetTasks;

// Packages extensions the way the Assistant app does when it publishes one:
// one 'dotnet publish' per host version, with Version and AssemblyName set,
// then a flat zip named {ProjectName}.{IntegrationVersion}.{Version}.zip.
partial class Build
{
    // The Assistant app publishes Assistant extensions for this main version only.
    const string AssistantIntegrationVersion = "1";

    [Parameter("Version of the packaged extensions. Default: the Version property of each project.")]
    public string? ExtensionVersion { get; }

    [Parameter("Sign the published files before they are zipped. Needs --sign-options.")]
    public bool SignExtensions { get; }

    [Parameter("Arguments after the folder for 'assistant-ext sign': the provider and its options.")]
    public string? SignOptions { get; }

    [Parameter("Path or command name of the assistant-ext tool. Default: assistant-ext.")]
    public string SignTool { get; } = "assistant-ext";

    AbsolutePath ExtensionsDirectory => RootDirectory / "artifacts" / "extensions";
    AbsolutePath PublishDirectory => ExtensionsDirectory / "publish";

    readonly List<PublishedExtension> _publishedExtensions = [];

    record PublishedExtension(string Name, string IntegrationVersion, string Version, AbsolutePath Directory);

    Target PublishExtensions => _ => _
        .DependsOn(Compile)
        .OnlyWhenDynamic(() => _projectsToBuild.Count > 0)
        .Executes(() =>
        {
            ExtensionsDirectory.CreateOrCleanDirectory();

            foreach (var project in _projectsToBuild)
            {
                var name = Path.GetFileNameWithoutExtension(project);
                var version = string.IsNullOrWhiteSpace(ExtensionVersion)
                    ? LoadProject(project).GetPropertyValue("Version")
                    : ExtensionVersion.Trim();
                var targets = GetPublishTargets(project).ToList();
                if (targets.Count == 0)
                {
                    Console.WriteLine($"No publish targets found for {name}. Skipping.");
                    continue;
                }

                // Same rule as the app: a project with project references keeps its assembly name,
                // because a global AssemblyName would also rename the referenced projects.
                var renameAssembly = !File.ReadAllText(project).Contains("<ProjectReference");

                foreach (var (configuration, integrationVersion) in targets)
                {
                    var output = PublishDirectory / name / integrationVersion;
                    Console.WriteLine($"Publishing {name} {version} ({configuration})");
                    DotNetPublish(settings =>
                    {
                        settings = settings
                            .SetProject(project)
                            .SetConfiguration(configuration)
                            .SetOutput(output)
                            .SetProperty("Version", version);
                        return renameAssembly ? settings.SetProperty("AssemblyName", $"{name}.{version}") : settings;
                    });

                    _publishedExtensions.Add(new(name, integrationVersion, version, output));
                }
            }
        });

    // Signs the whole publish folder in one run, so a dependency that several extensions ship is signed once.
    Target Sign => _ => _
        .DependsOn(PublishExtensions)
        .OnlyWhenStatic(() => SignExtensions)
        .OnlyWhenDynamic(() => _publishedExtensions.Count > 0)
        .Executes(() =>
        {
            Assert.False(string.IsNullOrWhiteSpace(SignOptions),
                "Signing was requested, but --sign-options is empty. Pass the provider and its options, for example 'azure-key-vault --azure-key-vault-url <url> ...'.");

            // Windows passes the command line to the tool as written, so quoted option values keep their quotes.
            var startInfo = new ProcessStartInfo(SignTool, $"sign \"{PublishDirectory}\" {SignOptions}")
            {
                UseShellExecute = false,
                WorkingDirectory = RootDirectory,
            };
            using var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException($"Could not start '{SignTool}'. Install it with 'dotnet tool install --global CW.Assistant.Extensions.Tool'.");
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, $"'{SignTool} sign' failed with exit code {process.ExitCode}. See its output above.");
        });

    Target PackExtensions => _ => _
        .DependsOn(PublishExtensions, Sign)
        .OnlyWhenDynamic(() => _publishedExtensions.Count > 0)
        .Executes(() =>
        {
            foreach (var extension in _publishedExtensions)
            {
                var zipPath = ExtensionsDirectory / $"{extension.Name}.{extension.IntegrationVersion}.{extension.Version}.zip";
                zipPath.DeleteFile();
                ZipFile.CreateFromDirectory(extension.Directory, zipPath, CompressionLevel.Optimal, includeBaseDirectory: false);
                Console.WriteLine($"Created {RootDirectory.GetRelativePathTo(zipPath)}");
            }
        });

    // Mirrors the Assistant app: Assistant extensions publish 'Release' for main version 1;
    // the other integrations publish each 'Release <host version>' configuration.
    IEnumerable<(string Configuration, string IntegrationVersion)> GetPublishTargets(string project)
    {
        var configurations = GetProjectConfigurations(project).ToList();
        if (IsAssistantProject(project))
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

    bool IsAssistantProject(string project)
    {
        var relative = NormalizePath(Path.GetRelativePath(RootDirectory / "src", project));
        return relative.StartsWith("Assistant/", StringComparison.OrdinalIgnoreCase);
    }
}
