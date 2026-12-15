using dRofusClient;
using dRofusClient.Bases;
using dRofusClient.Occurrences;
using dRofusClient.Windows;
using dRofusDeleteUnusedOccurrences.Collectors;
using NSubstitute;

namespace dRofusDeleteUnusedOccurrences.Tests;

public class dRofusOccurenceCollectorTests
{
    [Fact(Skip = "Just for manual testing")]
    internal async Task CollectorTest()
    {
        var client = new dRofusClientFactory().Create(dRofusServers.GetDefaultServer(), "fornebubanen", "09");
        var collector = new dRofusOccurenceCollector(client);

        var collectorArgs = new dRofusOccurenceCollectorArgs(
            ModelName: "U_F_BAS_FBU_RIE_XXX",
            StatusField: "occurrence_classification_156_classification_entry_id_code",
            ModelNameField: "composite_23");

        var result = await collector.Collect(collectorArgs, CancellationToken.None);

        Assert.NotNull(result);
    }

    static async Task<IdRofusClient> Setup(dRofusOccurenceCollectorArgs args)
    {
        var client = Substitute.For<IdRofusClient>();
        var deleteUnusedOccurrences = new dRofusOccurenceCollector(client);

        var occurrences = new List<dRofusOccurence>
        {
            new() { Id = 1 , AdditionalProperties = {{ "status_field", "F1"}}},
            new() { Id = 2 , AdditionalProperties = {{ "status_field", "F2"}}},
            new() { Id = 3 , AdditionalProperties = {{ "status_field", "F3"}}},
            new() { Id = 4 , AdditionalProperties = {{ "status_field", "F6"}}},
        };

        client.SendListAsync<dRofusOccurence>(HttpMethod.Get, Arg.Any<string>(), Arg.Any<dRofusOptionsBase>()).Returns(occurrences);

        await deleteUnusedOccurrences.Collect(args, CancellationToken.None);
        return client;
    }

    [Fact]
    internal async Task Collector_ReceivesCorrectArguments()
    {
        var args = new dRofusOccurenceCollectorArgs(
            ModelName: "U_F_BAS_FBU_RIE_XXX",
            StatusField: "occurrence_classification_156_classification_entry_id_code",
            ModelNameField: "composite_23");

        var client = await Setup(args);

        await client.Received(1).SendListAsync<dRofusOccurence>(HttpMethod.Get, Arg.Any<string>(), Arg.Any<dRofusOptionsBase>());
    }

    [Fact]
    internal async Task Collector_ReceivesCorrectArguments2()
    {
        var args = new dRofusOccurenceCollectorArgs(
            ModelName: "modelName",
            StatusField: "status_field",
            ModelNameField: "model_name");

        var client = await Setup(args);

        await client.Received(1).SendListAsync<dRofusOccurence>(HttpMethod.Get, Arg.Is<string>(str => str.Equals("occurrences")), Arg.Any<dRofusOptionsBase>());
    }

    [Fact]
    internal async Task Collector_ReceivesCorrectArguments3()
    {
        var args = new dRofusOccurenceCollectorArgs(
            ModelName: "modelName",
            StatusField: "status_field",
            ModelNameField: "model_name");

        var client = await Setup(args);

        await client.Received(1).SendListAsync<dRofusOccurence>(HttpMethod.Get, Arg.Any<string>(),
            Arg.Is<dRofusOptionsBase>(opt =>
                Equals("$select=id,status_field&$filter=model_name eq 'modelName'", opt.GetParameters())));
    }
}