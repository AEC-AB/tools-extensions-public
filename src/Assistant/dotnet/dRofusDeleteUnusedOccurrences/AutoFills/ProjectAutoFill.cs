using dRofusClient.Revit.Extensions;
using dRofusClient.Windows.Registries;

namespace dRofusDeleteUnusedOccurrences.AutoFills;

public class ProjectAutoFill : IAsyncAutoFillCollector<dRofusDeleteUnusedOccurrencesArgs>
{
    public Task<Dictionary<string, string>> GetAsync(dRofusDeleteUnusedOccurrencesArgs args, CancellationToken cancellationToken)
    {
        try
        {
            if (args.DRofusServer is null)
                throw new Exception("No dRofus server provided.");

            if (args.Database is null)
                throw new Exception("No dRofus database provided.");

            var projects = RegistryExtensions.GetStoredProjects(args.DRofusServer, args.Database);

            return projects.ToDictionaryTask();
        }
        catch (Exception e)
        {
            return new List<string> { "Error: " + e.Message }.ToDictionaryTask();
        }
    }
}