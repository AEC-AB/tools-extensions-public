using dRofusClient.Revit.Extensions;
using dRofusClient.Windows.Registries;

namespace dRofusDeleteUnusedOccurrences.AutoFills;

public class DatabaseAutoFill : IAsyncAutoFillCollector<dRofusDeleteUnusedOccurrencesArgs>
{
    public Task<Dictionary<string, string>> GetAsync(dRofusDeleteUnusedOccurrencesArgs args, CancellationToken cancellationToken)
    {
        try
        {
            ArgumentNullException.ThrowIfNull(args.DRofusServer);
            var databases = RegistryExtensions.GetStoredDatabases(args.DRofusServer);
            return databases.ToDictionaryTask();
        }
        catch (Exception e)
        {
            return new List<string> { "Error: " + e.Message }.ToDictionaryTask();
        }
    }
}