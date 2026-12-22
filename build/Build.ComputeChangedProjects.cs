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
        var gitFolder = Repository.Discover(EnvironmentInfo.WorkingDirectory);
        if (string.IsNullOrWhiteSpace(gitFolder))
        {
            BuildAllProjects("Git repository not found.");
            return;
        }
        var repositoryRoot = NormalizePath(Path.GetDirectoryName(Path.GetDirectoryName(gitFolder)!)!);
        var sourceDir = NormalizePath(Path.Combine(repositoryRoot, "src"));
        using var repo = new Repository(gitFolder);

        // GITHUB_BASE_REF is set but empty on push and workflow_dispatch runs: there is no base to diff against.
        if (string.IsNullOrWhiteSpace(PullRequestBaseBranch))
        {
            BuildAllProjects("No pull request base branch is set (not a pull request run).");
            return;
        }

        var headCommit = repo.Head?.Tip;
        if (headCommit == null)
        {
            BuildAllProjects("The checked-out branch has no commits.");
            return;
        }

        Commit baseCommit;
        // Only the pull_request event checks out the PR merge commit (pull_request_target checks out the base tip).
        // GITHUB_SHA must match HEAD so a different checkout in the same job is not mistaken for the merge commit.
        var isGitHubPullRequestMerge =
            string.Equals(Environment.GetEnvironmentVariable("GITHUB_ACTIONS"), "true", StringComparison.OrdinalIgnoreCase)
            && Environment.GetEnvironmentVariable("GITHUB_EVENT_NAME") == "pull_request"
            && string.Equals(headCommit.Sha, Environment.GetEnvironmentVariable("GITHUB_SHA"), StringComparison.OrdinalIgnoreCase);
        if (isGitHubPullRequestMerge && headCommit.Parents.Count() == 2)
        {
            // Reruns keep the original merge commit while the base branch may move on.
            // Its first parent is the base the merge was made against, so the selection stays tied to this revision.
            // Only trust this on GitHub: a local "merge main into my branch" commit would hide the branch's own changes.
            baseCommit = headCommit.Parents.First();
            Console.WriteLine($"Comparing against the pull request merge commit's first parent {baseCommit.Sha[..7]}.");
        }
        else
        {
            // On CI (fetch-depth 2) only the merge-commit path above is used; this branch lookup serves local runs.
            // Resolve 'main' as 'origin/main' first, so a stale local branch on a developer machine does not win.
            var otherBranch = PullRequestBaseBranch.StartsWith("origin/", StringComparison.Ordinal)
                ? repo.Branches[PullRequestBaseBranch]
                : repo.Branches[$"origin/{PullRequestBaseBranch}"] ?? repo.Branches[PullRequestBaseBranch];
            if (otherBranch?.Tip == null)
            {
                BuildAllProjects($"Base branch '{PullRequestBaseBranch}' not found or has no commits.");
                return;
            }
            baseCommit = otherBranch.Tip;
            Console.WriteLine($"Comparing against the tip of '{otherBranch.FriendlyName}' {baseCommit.Sha[..7]}.");
        }

        var changes = repo.Diff.Compare<TreeChanges>(
            baseCommit.Tree,
            headCommit.Tree
        );

        var projects = Directory.GetFiles(sourceDir, "*.csproj", SearchOption.AllDirectories)
            .Select(NormalizePath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var changedFiles = changes
            .Where(x => x.Status is ChangeKind.Added or ChangeKind.Modified or ChangeKind.Deleted or ChangeKind.Renamed)
            .SelectMany(x => new[] { x.Path, x.OldPath })
            .Where(path => !string.IsNullOrEmpty(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(project => project, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // The build tooling and this workflow decide how every project is built.
        var buildWideChange = changedFiles.FirstOrDefault(path =>
            path.StartsWith("build/", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(".nuke/", StringComparison.OrdinalIgnoreCase)
            || path.Equals(".github/workflows/build-dotnet-changed.yml", StringComparison.OrdinalIgnoreCase));
        if (buildWideChange != null)
        {
            BuildAllProjects($"Changed file '{buildWideChange}' can affect all projects.");
            return;
        }

        // MSBuild and NuGet pick these files up from a project's folder and its parents,
        // so a change affects every project under the file's folder (all projects when it is at the repository root).
        var changedBuildInputScopes = changedFiles
            .Where(path => Path.GetFileName(path).ToLowerInvariant() is "nuget.config" or "global.json" or ".editorconfig" or ".globalconfig"
                or "directory.build.props" or "directory.build.targets" or "directory.build.rsp" or "directory.packages.props")
            .Select(path => NormalizePath(Path.Combine(repositoryRoot, Path.GetDirectoryName(path)!)).TrimEnd('/') + "/")
            .ToList();

        var changedSourceFiles = changedFiles
            .Select(path => NormalizePath(Path.Combine(repositoryRoot, path)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var projectsToBuild = projects
            .Where(project => changedBuildInputScopes.Any(scope => project.StartsWith(scope, StringComparison.OrdinalIgnoreCase)))
            .ToList();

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

        // References are not followed: if an unselected project references a selected one, build everything.
        var referencingProject = projects.Except(projectsToBuild, StringComparer.OrdinalIgnoreCase).FirstOrDefault(project =>
            LoadProject(project).GetItems("ProjectReference")
                .Any(reference => projectsToBuild.Contains(NormalizePath(reference.GetMetadataValue("FullPath")), StringComparer.OrdinalIgnoreCase)));
        if (referencingProject != null)
        {
            BuildAllProjects($"'{referencingProject}' references a changed project.");
            return;
        }

        _projectsToBuild.AddRange(projectsToBuild
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(project => project, StringComparer.OrdinalIgnoreCase));

        // Print projects to build
        Console.WriteLine("The following projects will be built:");
        foreach (var project in _projectsToBuild)
        {
            Console.WriteLine(NormalizePath(Path.GetRelativePath(sourceDir, project)));
        }
    });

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
