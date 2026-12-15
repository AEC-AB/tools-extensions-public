using dRofusClient;
using dRofusClient.Bases;
using dRofusClient.Occurrences;
using NSubstitute;
using dRofusDeleteUnusedOccurrences.Collectors;

namespace dRofusDeleteUnusedOccurrences.Tests;

public sealed class dRofusDeleteUnusedOccurrencesTests
{
    static async Task<IdRofusClient> Setup(ActionType actionType)
    {
        var client = Substitute.For<IdRofusClient>();
        var deleteUnusedOccurrences = new dRofusDeleteUnusedOccurrences(client, "status_field");

        var occurrences = new List<dRofusOccurence>
        {
            new() { Id = 1 , AdditionalProperties = {{ "status_field", "F1"}}},
            new() { Id = 2 , AdditionalProperties = {{ "status_field", "F2"}}},
            new() { Id = 3 , AdditionalProperties = {{ "status_field", "F3"}}},
            new() { Id = 4 , AdditionalProperties = {{ "status_field", "F6"}}},
        };

        client.SendListAsync<dRofusOccurence>(HttpMethod.Get, Arg.Any<string>(), Arg.Any<dRofusOptionsBase>()).Returns(occurrences);

        await deleteUnusedOccurrences.DeleteUnusedOccurrences(
            modelName: "modelName",
            elementIds: new List<int>(),
            statusField: "status_field",
            modelNameField: "modelNameField",
            archiveStatus: "F6",
            waitStatus: "F2",
            lockedStatuses: ["F3", "F4", "F5"],
            actionType: actionType,
            cancellationToken: CancellationToken.None);
        return client;
    }

    [Fact]
    internal async Task DeleteUnusedOccurrences_CallsCollect()
    {
        var client = await Setup(ActionType.Run);

        await client.Received(1).SendListAsync<dRofusOccurence>(HttpMethod.Get, Arg.Any<string>(), Arg.Any<dRofusOptionsBase>());
    }

    [Fact]
    public async Task DeleteUnusedOccurrences_ReturnsCorrectActions()
    {
        // Arrange
        var statusField = "Status";
        var modelName = "TestModel";
        var modelNameField = "ModelName";
        var archiveStatus = "ARCHIVED";
        var waitStatus = "WAIT";
        var lockedStatuses = new[] { "LOCKED" };
        var elementIds = new[] { 1, 2 };

        // Test occurrences
        var occurrences = new List<dRofusOccurence>
        {
            new() { Id = 1, AdditionalProperties = { [statusField] = "ANY" } }, // Should be Skipped
            new() { Id = 3, AdditionalProperties = { [statusField] = "" } },   // Should be DeleteMissingStatus
            new() { Id = 4, AdditionalProperties = { [statusField] = archiveStatus } }, // SkippedArchived
            new() { Id = 5, AdditionalProperties = { [statusField] = waitStatus } },    // WaitStatus
            new() { Id = 6, AdditionalProperties = { [statusField] = "LOCKED" } },      // Archive
            new() { Id = 7, AdditionalProperties = { [statusField] = "UNLOCKED" } },    // DeleteStatus
        };

        // Use NSubstitute to create a fake client (no HTTP calls will be made)
        var fakeClient = Substitute.For<IdRofusClient>();
        var sut = new TestdRofusDeleteUnusedOccurrences(fakeClient, statusField, occurrences);

        // Act
        var result = await sut.DeleteUnusedOccurrences(
            modelName,
            elementIds,
            statusField,
            modelNameField,
            archiveStatus,
            waitStatus,
            lockedStatuses,
            ActionType.DryRun,
            CancellationToken.None);

        // Assert
        Assert.Equal(5, result.Items.Count);

        Assert.Contains(result.Items, i => i.dRofusOccurenceId == 3 && i.ActionToTake == OccurrenceAction.DeleteMissingStatus);
        Assert.Contains(result.Items, i => i.dRofusOccurenceId == 4 && i.ActionToTake == OccurrenceAction.SkippedArchived);
        Assert.Contains(result.Items, i => i.dRofusOccurenceId == 5 && i.ActionToTake == OccurrenceAction.WaitStatus);
        Assert.Contains(result.Items, i => i.dRofusOccurenceId == 6 && i.ActionToTake == OccurrenceAction.Archive);
        Assert.Contains(result.Items, i => i.dRofusOccurenceId == 7 && i.ActionToTake == OccurrenceAction.DeleteStatus);

        // Check AsText output
        var text = result.AsText();
        Assert.Contains("Processing of 6 items", text);
        Assert.Contains("to be skipped because they exist in model", text);
        Assert.Contains("to be deleted because they have no status", text);
        Assert.Contains("to be deleted because they have status that is not locked", text);
        Assert.Contains("to be archived", text);
        Assert.Contains("to be skipped because they have archive status", text);
        Assert.Contains("to be skipped because they have wait status", text);
    }
}