using Microsoft.Build.Locator;
using Nuke.Common;

partial class Build : NukeBuild
{
    [Parameter("Pull request base branch")]
    public string PullRequestBaseBranch { get; } = Environment.GetEnvironmentVariable("GITHUB_BASE_REF") ?? "origin/main";

    [Parameter("Extension projects to build, by .csproj name, or 'all'. Default: the projects changed against the base branch.")]
    public string[] Extensions { get; } = [];

    public static int Main()
    {
        if (!MSBuildLocator.IsRegistered)
        {
            MSBuildLocator.RegisterDefaults();
        }
        return Execute<Build>(x => x.Final);
    }
}
