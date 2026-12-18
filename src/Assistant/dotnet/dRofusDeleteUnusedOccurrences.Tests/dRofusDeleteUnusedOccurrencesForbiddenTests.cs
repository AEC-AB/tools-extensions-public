using System.Net;
using CW.Assistant.Extensions.Contracts;
using dRofusClient;
using dRofusClient.Bases;
using dRofusClient.Occurrences;
using NSubstitute;

namespace dRofusDeleteUnusedOccurrences.Tests;

/// <summary>
/// Items dRofus refuses with 403 Forbidden are skipped and listed, and the run is reported as partially succeeded.
/// </summary>
public sealed class dRofusDeleteUnusedOccurrencesForbiddenTests
{
    const string StatusField = "status_field";

    static IdRofusClient CreateClient()
    {
        var client = Substitute.For<IdRofusClient>();

        // None of these are in the model (no element ids are passed), so:
        // 1 -> DeleteMissingStatus, 2 -> DeleteStatus, 3 -> DeleteStatus, 4 -> Archive
        var occurrences = new List<dRofusOccurence>
        {
            new() { Id = 1 },
            new() { Id = 2, AdditionalProperties = { { StatusField, "UNLOCKED" } } },
            new() { Id = 3, AdditionalProperties = { { StatusField, "UNLOCKED" } } },
            new() { Id = 4, AdditionalProperties = { { StatusField, "LOCKED" } } },
        };

        client.SendListAsync<dRofusOccurence>(HttpMethod.Get, Arg.Any<string>(), Arg.Any<dRofusOptionsBase>())
            .Returns(occurrences);

        return client;
    }

    static void FailDeleteOf(IdRofusClient client, int id, HttpStatusCode statusCode)
    {
        client.SendAsync<dRofusOccurence>(
                HttpMethod.Delete,
                Arg.Is<string>(path => path.EndsWith($"/{id}")),
                Arg.Any<dRofusOptionsBase>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException<dRofusOccurence>(
                new HttpRequestException($"Response status code does not indicate success: {(int)statusCode} ({statusCode}).", null, statusCode)));
    }

    static void FailStatusUpdateOf(IdRofusClient client, int id, HttpStatusCode statusCode)
    {
        client.SendAsync<dRofusOccurence>(
                HttpMethod.Patch,
                Arg.Is<string>(path => path.EndsWith($"/{id}")),
                Arg.Any<dRofusOptionsBase>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException<dRofusOccurence>(
                new HttpRequestException($"Response status code does not indicate success: {(int)statusCode} ({statusCode}).", null, statusCode)));
    }

    static int PatchCallsFor(IdRofusClient client, int id) =>
        client.ReceivedCalls().Count(call =>
            call.GetMethodInfo().Name == nameof(IdRofusClient.SendAsync) &&
            call.GetArguments() is [HttpMethod method, string path, ..] &&
            method == HttpMethod.Patch &&
            path.EndsWith($"/{id}"));

    static Task<dRofusDeleteUnusedOccurrencesResult> Run(IdRofusClient client, string? failedDeleteStatus = null) =>
        new dRofusDeleteUnusedOccurrences(client, StatusField).DeleteUnusedOccurrences(
            modelName: "modelName",
            elementIds: new List<int>(),
            statusField: StatusField,
            modelNameField: "modelNameField",
            archiveStatus: "ARCHIVED",
            waitStatus: "WAIT",
            lockedStatuses: ["LOCKED"],
            actionType: ActionType.Run,
            cancellationToken: CancellationToken.None,
            failedDeleteStatus: failedDeleteStatus);

    [Fact]
    public async Task Forbidden_delete_is_skipped_and_reported_as_partially_succeeded()
    {
        var client = CreateClient();
        FailDeleteOf(client, 2, HttpStatusCode.Forbidden);

        var result = await Run(client);

        Assert.Equal(ExecutionResult.PartiallySucceeded, result.Result);
        var failed = Assert.Single(result.FailedItems);
        Assert.Equal(2, failed.dRofusOccurenceId);
        Assert.Equal("Delete", failed.Operation);

        // The items after the forbidden one are still deleted
        await client.Received(1).SendAsync<dRofusOccurence>(
            HttpMethod.Delete, Arg.Is<string>(p => p.EndsWith("/3")), Arg.Any<dRofusOptionsBase>(), Arg.Any<CancellationToken>());

        var text = result.AsText();
        Assert.Contains("Partially succeeded", text);
        Assert.Contains("Number of items that failed and were skipped: 1", text);
        Assert.Contains("2: Delete failed - Forbidden (403)", text);

        Assert.Contains("2,UNLOCKED,DeleteStatus,FAILED: Delete - Forbidden (403)", result.AsCsv());
    }

    [Fact]
    public async Task No_failures_is_reported_as_succeeded()
    {
        var result = await Run(CreateClient());

        Assert.Equal(ExecutionResult.Succeeded, result.Result);
        Assert.Empty(result.FailedItems);
        Assert.DoesNotContain("failed and were skipped", result.AsText());
    }

    [Fact]
    public async Task Other_http_errors_still_fail_the_run()
    {
        var client = CreateClient();
        FailDeleteOf(client, 2, HttpStatusCode.InternalServerError);

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => Run(client));

        Assert.Contains("Failed to delete items", exception.Message);
    }

    [Fact]
    public async Task Failed_delete_status_is_set_on_items_that_could_not_be_deleted()
    {
        var client = CreateClient();
        FailDeleteOf(client, 2, HttpStatusCode.Forbidden);

        var result = await Run(client, failedDeleteStatus: "XX");

        Assert.Equal(ExecutionResult.PartiallySucceeded, result.Result);
        var failed = Assert.Single(result.FailedItems);
        Assert.Equal(2, failed.dRofusOccurenceId);
        Assert.Equal("XX", failed.StatusSet);
        Assert.Null(failed.StatusError);

        // Status is set only on the item that failed, not on the deleted ones
        Assert.Equal(1, PatchCallsFor(client, 2));
        Assert.Equal(0, PatchCallsFor(client, 3));

        Assert.Contains("2: Delete failed - Forbidden (403); status set to XX", result.AsText());
        Assert.Contains("2,UNLOCKED,DeleteStatus,FAILED: Delete - Forbidden (403); status set to XX", result.AsCsv());
    }

    [Fact]
    public async Task No_failed_delete_status_leaves_failed_items_unchanged()
    {
        var client = CreateClient();
        FailDeleteOf(client, 2, HttpStatusCode.Forbidden);

        var result = await Run(client);

        var failed = Assert.Single(result.FailedItems);
        Assert.Null(failed.StatusSet);
        Assert.Equal(0, PatchCallsFor(client, 2));
    }

    [Fact]
    public async Task Failure_to_set_failed_delete_status_is_reported_not_thrown()
    {
        var client = CreateClient();
        FailDeleteOf(client, 2, HttpStatusCode.Forbidden);
        FailStatusUpdateOf(client, 2, HttpStatusCode.Forbidden);

        var result = await Run(client, failedDeleteStatus: "XX");

        Assert.Equal(ExecutionResult.PartiallySucceeded, result.Result);
        var failed = Assert.Single(result.FailedItems);
        Assert.Null(failed.StatusSet);
        Assert.Equal("could not set status XX: Forbidden (403)", failed.StatusError);
        Assert.Contains("2: Delete failed - Forbidden (403); could not set status XX: Forbidden (403)", result.AsText());
    }
}
