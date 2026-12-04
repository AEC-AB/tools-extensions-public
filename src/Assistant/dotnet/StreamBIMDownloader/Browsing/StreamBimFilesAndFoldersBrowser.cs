using System.Runtime.Versioning;
using CW.Assistant.Extensions.Contracts.Browsing;

namespace StreamBIMDownloader;

[SupportedOSPlatform("windows")]
public sealed class StreamBimFilesAndFoldersBrowser : IOnlineBrowser<StreamBIMDownloaderArgs>, IOnlineBrowserSession
{
    private readonly StreamBimContentBrowsing _browser = new();

    public void Dispose() => _browser.Dispose();

    public Task<OnlineBrowserLocation> GetLocationAsync(
        StreamBIMDownloaderArgs args,
        OnlineBrowserItemReference reference,
        CancellationToken cancellationToken)
        => _browser.GetLocationAsync(args.ApplicationName, args.ProjectValue, reference, cancellationToken);

    public Task<OnlineBrowserPage> GetChildrenAsync(
        StreamBIMDownloaderArgs args,
        OnlineBrowserPageRequest request,
        CancellationToken cancellationToken)
        => _browser.GetChildrenAsync(args.ApplicationName, args.ProjectValue, request, cancellationToken);
}
