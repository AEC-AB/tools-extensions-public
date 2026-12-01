using System.Runtime.Versioning;
using CW.Assistant.Extensions.Contracts.Browsing;

namespace StreamBIMUploader;

[SupportedOSPlatform("windows")]
public sealed class StreamBimTargetFolderBrowser : IOnlineBrowser<StreamBIMUploaderArgs>, IOnlineBrowserSession
{
    private readonly StreamBimContentBrowsing _browser = new();

    public void Dispose() => _browser.Dispose();

    public Task<OnlineBrowserPage> GetChildrenAsync(StreamBIMUploaderArgs args, OnlineBrowserPageRequest request, CancellationToken cancellationToken) =>
        _browser.GetChildrenAsync(args.ApplicationName, args.ProjectValue, request, cancellationToken);

    public Task<OnlineBrowserLocation> GetLocationAsync(StreamBIMUploaderArgs args, OnlineBrowserItemReference reference, CancellationToken cancellationToken) =>
        _browser.GetLocationAsync(args.ApplicationName, args.ProjectValue, reference, cancellationToken);
}
