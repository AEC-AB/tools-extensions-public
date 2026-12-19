using RevitExtensionDemo.Forma.Responses.GetAllHubs;
using RevitExtensionDemo.Forma.Responses.GetAllProjects;
using RevitExtensionDemo.Forma.Responses.GetFolderContent;
using RevitExtensionDemo.Forma.Responses.GetTopFolders;

namespace RevitExtensionDemo.Forma;

public class FormaClient
{
    private readonly IExtensionHttpClient _client;

    public FormaClient(IExtensionHttpClient client)
    {
        _client = client;
    }

    private static T GetResult<T>(RequestResult<T> response)
    {
        if ((int)response.StatusCode > 299)
            throw new Exception(response.ReasonPhrase);
        return response.Result ?? throw new InvalidOperationException($"Forma returned an empty response body (HTTP {(int)response.StatusCode}).");
    }

    public GetAllHubsResponse GetHubs()
    {
        return GetResult(_client.GetAsJson<GetAllHubsResponse>("project/v1/hubs"));
    }

    public GetAllProjectsResponse GetProjects(string hubId)
    {
        return GetResult(_client.GetAsJson<GetAllProjectsResponse>($"project/v1/hubs/{hubId}/projects"));
    }

    public GetFolderContentResponse GetFolderContents(string projectId, string folderId)
    {
        return GetResult(_client.GetAsJson<GetFolderContentResponse>($"data/v1/projects/{projectId}/folders/{folderId}/contents"));
    }

    public GetTopFoldersResponse GetTopFolders(string hubId, string projectId)
    {
        return GetResult(_client.GetAsJson<GetTopFoldersResponse>($"project/v1/hubs/{hubId}/projects/{projectId}/topFolders"));
    }
}