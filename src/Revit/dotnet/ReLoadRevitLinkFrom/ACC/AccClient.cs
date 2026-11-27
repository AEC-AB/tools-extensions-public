using System.Net.Http;
using System.Text.Json;
using System.Net;
using CW.Assistant.Extensions;
using ReLoadRevitLinkFrom.ACC.Responses;

namespace ReLoadRevitLinkFrom.ACC;

public class AccClient(IExtensionHttpClient client)
{
    private const string FolderWhat = "the folder";
    private const string FolderCheck = "check the Folder ID or Folder Path";

    private readonly IExtensionHttpClient _client = client;
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public GetFolderContentResponse.Root GetFolderContents(string projectId, string folderId)
    {
        var encodedFolderId = WebUtility.UrlEncode(folderId);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"data/v1/projects/{projectId}/folders/{encodedFolderId}/contents");

        HttpResponseMessage response;
        string json;
        try
        {
            response = _client.Send(request);
            json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        }
        catch (HttpRequestException e)
        {
            throw new AccRequestException("Could not reach Autodesk Docs. Check your internet connection and try again.", e);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw AccRequestException.FromStatus(response.StatusCode, FolderWhat, FolderCheck);

            GetFolderContentResponse.Root? result;
            try
            {
                result = JsonSerializer.Deserialize<GetFolderContentResponse.Root>(json, _jsonOptions);
            }
            catch (JsonException e)
            {
                throw new AccRequestException("Autodesk Docs returned folder contents in an unexpected format. Try again later.", e);
            }

            return result ?? throw new AccRequestException("Autodesk Docs returned an empty response for the folder. Try again later.");
        }
    }

    public GetTopFoldersResponse.Root GetTopFolders(string hubId, string projectId)
    {
        RequestResult<GetTopFoldersResponse.Root> response;
        try
        {
            response = _client.GetAsJson<GetTopFoldersResponse.Root>($"project/v1/hubs/{hubId}/projects/{projectId}/topFolders");
        }
        catch (HttpRequestException e)
        {
            throw new AccRequestException("Could not reach Autodesk Docs. Check your internet connection and try again.", e);
        }

        return response.GetResult("the project folders", "check that your Autodesk account has access to the project");
    }
}
