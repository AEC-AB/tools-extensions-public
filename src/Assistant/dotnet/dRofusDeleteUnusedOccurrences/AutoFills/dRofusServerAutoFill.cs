
using dRofusClient;

namespace dRofusDeleteUnusedOccurrences.AutoFills;

public class dRofusServerAutoFill : IAsyncAutoFillCollector<dRofusDeleteUnusedOccurrencesArgs>
{
    public Task<Dictionary<string, string>> GetAsync(dRofusDeleteUnusedOccurrencesArgs args, CancellationToken cancellationToken)
    {
        var servers = dRofusServers.GetServers().ToDictionary(s => s.Adress, s => s.Adress);
        return Task.FromResult(servers);
    }
}