using dRofusClient;
using dRofusClient.PropertyMeta;
using dRofusClient.Windows;
using dRofusDeleteUnusedOccurrences.Helpers;

namespace dRofusDeleteUnusedOccurrences.AutoFills;

public class dRofusStatusFieldAutoFill : IAsyncAutoFillCollector<dRofusDeleteUnusedOccurrencesArgs>
{
    private static Dictionary<string, string>? _cache;
    private static DateTime _cacheTimestamp;

    public async Task<Dictionary<string, string>> GetAsync(dRofusDeleteUnusedOccurrencesArgs args, CancellationToken cancellationToken)
    {
        // Check cache validity (1 minute)
        if (_cache != null && (DateTime.UtcNow - _cacheTimestamp).TotalMinutes < 1)
        {
            return _cache;
        }

        var result = await ThreadHelper.RunOnStaThreadAsync(async () =>
        {
            try
            {
                var client = new dRofusClientFactory().ConfigureLoginPromptHandler(factory => new DialogPromptHandler(factory)).CreateActive();
                var options = await client.GetPropertyMetaAsync(dRofusType.Occurrences, dRofusOptions.PropertyMeta(4), cancellationToken);

                var dict = new Dictionary<string, string>();
                foreach (var option in options)
                {
                    dict.Add(option.Id, $"{option.GetTitle()}");
                }
                return dict;
            }
            catch (Exception e)
            {
                return new Dictionary<string, string> { { "Error", e.Message } };
            }
        });

        // Update cache
        _cache = result ?? new Dictionary<string, string> { { "Error", "Failed to retrieve status fields." } };
        _cacheTimestamp = DateTime.UtcNow;

        return _cache;
    }
}
