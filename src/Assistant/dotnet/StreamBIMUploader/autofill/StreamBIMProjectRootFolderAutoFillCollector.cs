using System.Runtime.Versioning;

namespace StreamBIMUploader;

[SupportedOSPlatform("windows")]
internal class StreamBIMProjectRootFolderAutoFillCollector : IAsyncAutoFillCollector<StreamBIMUploaderArgs>
{
    public async Task<Dictionary<string, string>> GetAsync(StreamBIMUploaderArgs args, CancellationToken cancellationToken)
    {
        try
        {
            return await StreamBimProjectRootFolderCollector.CollectAsync(args.ApplicationName, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
    }
}
