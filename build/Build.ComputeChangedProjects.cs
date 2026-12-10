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
            // A pull request checkout has only the remote-tracking branch, so resolve 'main' as 'origin/main' first.
            // The local branch is only a fallback, so a stale local branch on a developer machine does not win.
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

        // Files outside src/ (other than docs and images) and repo-wide build inputs can affect every project.
        var buildWideChange = changedFiles.FirstOrDefault(path =>
            Path.GetFileName(path).ToLowerInvariant() is "nuget.config" or "global.json" or "directory.packages.props"
            || (!path.StartsWith("src/", StringComparison.OrdinalIgnoreCase)
                && !path.StartsWith("docs/", StringComparison.OrdinalIgnoreCase)
                && Path.GetExtension(path).ToLowerInvariant() is not (".md" or ".png" or ".svg" or ".jpg" or ".gif")));
        if (buildWideChange != null)
        {
            BuildAllProjects($"Changed file '{buildWideChange}' can affect all projects.");
            return;
        }

        var changedPropsFiles = changedFiles
            .Where(path => Path.GetFileName(path) is "Directory.Build.props" or "Directory.Build.targets")
            .ToList();

        var changedSourceFiles = changedFiles
            .Select(path => NormalizePath(Path.Combine(repositoryRoot, path)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var projectsToBuild = new List<string>();

        // If any Directory.Build.props or Directory.Build.targets files changed, rebuild all projects in the corresponding integration (all projects in subdirectories of the changed props file)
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
