using dRofusClient;
using dRofusClient.Occurrences;

namespace dRofusDeleteUnusedOccurrences.Collectors;

public class dRofusOccurenceCollector(IdRofusClient client)
{
    readonly IdRofusClient _client = client;

    public Task<List<dRofusOccurence>> Collect(dRofusOccurenceCollectorArgs args, CancellationToken cancellationToken)
    {
        var options = dRofusOptions.List()
            .Select([nameof(dRofusOccurence.Id), args.StatusField])
            .Filter(dRofusFilter.Eq(args.ModelNameField, args.ModelName));

        return _client.GetOccurrencesAsync(options, cancellationToken);
    }
}