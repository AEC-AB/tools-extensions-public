using Omega365Downloader.ApiClient;

namespace Omega365Downloader;

/// <summary>
/// Represents the inputs to an Assistant extension.
/// This class is used for defining the inputs required by the extension.
/// The properties in this class are parsed into UI elements in the Extension Task configuration in Assistant.
/// </summary>
public class Omega365DownloaderArgs
{
    [ControlType(ControlType.Password)]
    [Description("API key")]
    [ControlData(ToolTip = "Add company name in 'name' field and API key to the 'password' field")]
    public string ApplicationName { get; set; } = "Omega365Downloader";

    [Description("View name")]
    public string? ViewName { get; set; }

    [CustomAutoFill(typeof(ControlNameAutoFillCollector))]
    public Dictionary<string, string> SearchCriteria { get; set; } = [];

    [Description("Download directory")]
    [ControlType(ControlType.Browse)]
    [ControlSettings("SelectFolder", "true")]
    public string? DownloadDirectory { get; set; }

    internal class ControlNameAutoFillCollector : IAsyncAutoFillCollector<Omega365DownloaderArgs>
    {
        public async Task<Dictionary<string, string>> GetAsync(Omega365DownloaderArgs args, CancellationToken cancellationToken)
        {
            var result = new Dictionary<string, string>();
            try
            {
                foreach (var item in OmegaFields.All)
                {
                    result.Add(item, item);
                }
            }
            catch { }
            return await Task.FromResult(result);
        }
    }
}