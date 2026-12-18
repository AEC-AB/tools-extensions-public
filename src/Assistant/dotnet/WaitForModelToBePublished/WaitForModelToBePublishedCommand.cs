using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using CW.Assistant.Extensions;

namespace WaitForModelToBePublished;

public class WaitForModelToBePublishedCommand : IAssistantExtension<WaitForModelToBePublishedArgs>
{
    public async Task<IExtensionResult> RunAsync(IAssistantExtensionContext context, WaitForModelToBePublishedArgs args, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(args.ProjectId))
            return Result.Text.Failed("No project id provided");

        if (args.ModelIds?.Any() is not true)
            return Result.Text.Failed("No model ids provided");

        var message = string.Empty;

        var idNamePairs = new List<(string Id, string Name)>();
        foreach (var itemId in args.ModelIds)
        {
            var itemName = await GetItemName(args.HttpClient, args.ProjectId, itemId, cancellationToken);
            if (itemName is null)
            {
                message += $"Could not find model with id {itemId}\n";
                continue;
            }
            var name = Path.GetFileNameWithoutExtension(itemName);
            idNamePairs.Add((itemId, name));
        }

        if (idNamePairs.Any() is not true)
            return Result.Text.Failed("No models found");

        var notCompletedIds = idNamePairs.ToList();
        while (notCompletedIds.Any())
        {
            var waitingForModelIds = new List<(string Id, string Name)>();
            foreach (var itemIdNamePair in idNamePairs)
            {
                var publishStatus = await GetModelStatus(args.HttpClient, args.ProjectId, itemIdNamePair.Id, cancellationToken);
                if (publishStatus.Status == "committed")
                {
                    waitingForModelIds.Add(itemIdNamePair);
                    continue;
                }

                if (publishStatus.Status is null)
                {
                    if (publishStatus.ErrorMessage is not null)
                        message += $"Model {itemIdNamePair.Name} failed to get status: {publishStatus.ErrorMessage}\n";
                    else
                        message += $"Model {itemIdNamePair.Name} is not being published";
                    continue;
                }

                message += $"Model {itemIdNamePair.Name} is finished publishing\n";
            }
            notCompletedIds = waitingForModelIds;
            if (notCompletedIds.Any())
                await Task.Delay(5000, cancellationToken);
        }

        if (idNamePairs.Count != args.ModelIds.Count)
            return Result.Text.PartiallySucceeded("Some models were not found");

        return Result.Text.Succeeded(message);
    }

    private static async Task<string?> GetItemName(IExtensionHttpClient httpClient, string projectId, string itemId, CancellationToken cancellationToken)
    {
        var getItemUrl = $"https://developer.api.autodesk.com/data/v1/projects/{projectId}/items/{itemId}";
        var request = new HttpRequestMessage(HttpMethod.Get, getItemUrl);
        var response = await httpClient.SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode is not true)
        {
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                throw new UnauthorizedAccessException("Unauthorized. Make sure you are signed in to Autodesk");

            return null;
        }

        var responseBodyJson = await response.Content.ReadAsStringAsync(cancellationToken);
        var responseBody = JsonSerializer.Deserialize<GetItem.Root>(responseBodyJson);
        return responseBody?.Data.Attributes.DisplayName ?? responseBody?.Data.Attributes.Name;
    }

    private static async Task<PublishStatusResult> GetModelStatus(IExtensionHttpClient httpClient, string projectId, string itemId, CancellationToken cancellationToken)
    {
        var statusUrl = $"https://developer.api.autodesk.com/data/v1/projects/{projectId}/commands";
        var requestBody = GetPublishStatusRequestFactory.CreateRequest(itemId);
        var content = new StringContent(JsonSerializer.Serialize(requestBody));
        content.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.api+json");
        var request = new HttpRequestMessage(HttpMethod.Post, statusUrl)
        {
            Content = content
        };
        var response = await httpClient.SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode is not true)
            return new PublishStatusResult { ErrorMessage = response.ReasonPhrase };
        var responseBodyJson = await response.Content.ReadAsStringAsync(cancellationToken);
        var responseBody = JsonSerializer.Deserialize<GetPublishModelJob.Root>(responseBodyJson);
        if (responseBody is null)
            return new PublishStatusResult();
        var publishStatus = CreatePublishStatusResult(responseBody);
        return publishStatus;
    }


    private static PublishStatusResult CreatePublishStatusResult(GetPublishModelJob.Root response)
    {
        if (response.Data is null)
            return new PublishStatusResult();

        return new PublishStatusResult { Status = response.Data.Attributes.Status };
    }
}

#region Models

public class PublishStatusResult
{
    public string? ErrorMessage { get; set; }
    public string? Status { get; set; }
}

internal sealed class GetPublishModelJob
{
    internal sealed class Root
    {
        [JsonPropertyName("data")]
        public Data? Data { get; set; }
    }

    internal sealed class Data
    {
        [JsonPropertyName("attributes")]
        public Attributes Attributes { get; set; } = null!;

    }

    internal sealed class Attributes
    {
        [JsonPropertyName("status")]
        public string Status { get; set; } = null!;
    }
}

public static class GetPublishStatusRequestFactory
{
    public static object CreateRequest(string itemId)
    {
        return new
        {
            jsonapi = new
            {
                version = "1.0"
            },
            data = new
            {
                type = "commands",
                attributes = new
                {
                    extension = new
                    {
                        type = "commands:autodesk.bim360:C4RModelGetPublishJob",
                        version = "1.0.0"
                    }
                },
                relationships = new
                {
                    resources = new
                    {
                        data = new[]
                        {
                               new { type = "items", id = itemId }
                            }
                    }
                }
            },
        };
    }
}

internal class GetItem
{
    internal sealed class Root
    {
        [JsonPropertyName("data")]
        public Data Data { get; set; } = null!;
    }
    internal sealed class Data
    {
        [JsonPropertyName("attributes")]
        public Attributes Attributes { get; set; } = null!;
    }

    internal sealed class Attributes
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = null!;

        [JsonPropertyName("displayName")]
        public string DisplayName { get; set; } = null!;
    }
}

#endregion