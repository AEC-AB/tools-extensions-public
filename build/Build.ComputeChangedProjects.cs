using LibGit2Sharp;
using Microsoft.Build.Evaluation;
using Microsoft.Build.Globbing;
using Nuke.Common;
using Nuke.Common.Utilities.Collections;

partial class Build : NukeBuild
{
    private readonly Dictionary<string, Project> _loadedProject = [];

    private readonly List<string> _projectsToBuild = [];

    Target ComputeChangedProjects => _ => _
        .Executes(() =>
    {
        if (SelectNamedProjects())
            return;

        var gitFolder = Repository.Discover(EnvironmentInfo.WorkingDirectory);
        if (string.IsNullOrWhiteSpace(gitFolder))
        {
            BuildAllProjects("Git repository not found.");
            return;
        }
        var repositoryRoot = NormalizePath(Path.GetDirectoryName(Path.GetDirectoryName(gitFolder)!)!);
        var sourceDir = NormalizePath(Path.Combine(repositoryRoot, "src"));
        using var repo = new Repository(gitFolder);

        var currentBranch = repo.Head;
        // A commit SHA works as the base too, for example the commit before a push.
        var otherTip = repo.Branches[PullRequestBaseBranch]?.Tip
            ?? (IsCommitSha(PullRequestBaseBranch) ? repo.Lookup<Commit>(PullRequestBaseBranch) : null);
        if (currentBranch?.Tip == null || otherTip == null)
        {
            BuildAllProjects($"Base branch '{PullRequestBaseBranch}' not found or has no commits.");
            return;
        }

        var changes = repo.Diff.Compare<TreeChanges>(
            otherTip.Tree,
            currentBranch.Tip.Tree
        );

        var projects = Directory.GetFiles(sourceDir, "*.csproj", SearchOption.AllDirectories)
            .Select(NormalizePath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var changedFiles = changes
            .Where(x => x.Status is ChangeKind.Added or ChangeKind.Modified or ChangeKind.Deleted or ChangeKind.Renamed)
            .Select(x => x.Path)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(project => project, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var changedPropsFiles = changedFiles
            .Where(path => Path.GetFileName(path) == "Directory.Build.props")
            .ToList();

        var changedSourceFiles = changedFiles
            .Select(path => NormalizePath(Path.Combine(repositoryRoot, path)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var projectsToBuild = new List<string>();

        // If any Directory.Build.props files changed, rebuild all projects in the corresponding integration (all projects in subdirectories of the changed props file)
        if (changedPropsFiles.Count > 0)
        {
            var changedProps = changedPropsFiles
                .Select(path => Path.GetDirectoryName(path)!)!
                .Select(dir => NormalizePath(dir))
                .ToList();

            var subProjects = projects
                 .Where(projDir => changedProps.Any(c => projDir.Contains(c)));

            projectsToBuild.AddRange(subProjects);
        }

        foreach (var projectPath in projects)
        {
            var projectDirectory = NormalizePath(Path.GetDirectoryName(projectPath)!);
            var hasChangesInProjectDirectory = changedSourceFiles.Any(path =>
                path.StartsWith(projectDirectory + "/", StringComparison.OrdinalIgnoreCase));
            if (hasChangesInProjectDirectory)
            {
                projectsToBuild.Add(projectPath);
                continue;
            }

            var linkedSourceFiles = LoadProject(projectPath)
                .GetItems("Compile")
                .Select(item => NormalizePath(item.GetMetadataValue("FullPath")))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (changedSourceFiles.Overlaps(linkedSourceFiles))
            {
                projectsToBuild.Add(projectPath);
                continue;
            }

            if (ChangedFilesMatchCompileIncludes(projectPath, changedSourceFiles))
            {
                projectsToBuild.Add(projectPath);
            }
        }

        _projectsToBuild.AddRange(projectsToBuild
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(project => project, StringComparer.OrdinalIgnoreCase));

        // Print projects to build
        Console.WriteLine("The following projects will be built:");
        foreach (var project in _projectsToBuild)
        {
            Console.WriteLine(project.TrimStart(sourceDir).TrimStart('/'));
        }
    });

    // --extensions selects projects by name instead of by change; 'all' selects every project.
    bool SelectNamedProjects()
    {
        var names = Extensions
            .SelectMany(value => value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Where(name => !name.Equals("changed", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (names.Count == 0)
            return false;

        var projects = Directory.GetFiles(RootDirectory / "src", "*.csproj", SearchOption.AllDirectories)
            .Select(NormalizePath)
            .OrderBy(project => project, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var selected = names.Any(name => name.Equals("all", StringComparison.OrdinalIgnoreCase))
            ? projects
            : names.SelectMany(name =>
            {
                var matches = projects
                    .Where(project => Path.GetFileNameWithoutExtension(project).Equals(name, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                Assert.True(matches.Count > 0,
                    $"No project named '{name}' under src. Use the .csproj file name without extension, 'all' or 'changed'.");
                return matches;
            });

        _projectsToBuild.AddRange(selected.Distinct(StringComparer.OrdinalIgnoreCase));

        Console.WriteLine("The following projects will be built:");
        foreach (var project in _projectsToBuild)
        {
            Console.WriteLine(NormalizePath(Path.GetRelativePath(RootDirectory / "src", project)));
        }
        return true;
    }

    static bool IsCommitSha(string value) =>
        value.Length is >= 7 and <= 40 && value.All(Uri.IsHexDigit);

    void BuildAllProjects(string reason)
    {
        var sourceDir = NormalizePath(Path.Combine(EnvironmentInfo.WorkingDirectory, "src"));
        var projects = Directory.GetFiles(sourceDir, "*.csproj", SearchOption.AllDirectories)
            .Select(NormalizePath)
            .OrderBy(project => project, StringComparer.OrdinalIgnoreCase)
            .ToList();

        Console.WriteLine($"ComputeChangedProjects fallback: {reason} Building all projects.");
        _projectsToBuild.AddRange(projects);
    }

    bool ChangedFilesMatchCompileIncludes(string projectPath, IReadOnlySet<string> changedSourceFiles)
    {
        var projectDirectory = Path.GetDirectoryName(projectPath)!;
        var compileIncludes = LoadProject(projectPath)
            .Xml.Items
            .Where(item => string.Equals(item.ItemType, "Compile", StringComparison.OrdinalIgnoreCase))
            .Select(item => item.Include)
            .Where(include => !string.IsNullOrWhiteSpace(include))
            .Select(include => MSBuildGlob.Parse(projectDirectory, include!))
            .ToList();

        return changedSourceFiles.Any(changedSourceFile =>
            compileIncludes.Any(include => include.IsMatch(changedSourceFile)));
    }

    static string NormalizePath(string path) =>
        path.Replace('\\', '/').Trim();
}
