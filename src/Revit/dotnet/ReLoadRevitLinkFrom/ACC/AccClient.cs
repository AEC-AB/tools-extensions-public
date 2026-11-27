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
    private const string NoConnectionMessage = "Could not reach Autodesk Docs. Check your internet connection and try again.";
    private const string TimeoutMessage = "Autodesk Docs did not respond in time. Try again later.";

    /// <summary>
    /// Stops paging if Autodesk Docs keeps returning next links, so a bad response cannot loop forever.
    /// At 200 items per page this allows 100 000 items in one folder.
    /// </summary>
    internal const int MaxFolderPages = 500;

    private readonly IExtensionHttpClient _client = client;
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Returns all items in the folder. Autodesk Docs returns at most 200 items per page,
    /// so this follows <c>links.next</c> and merges <c>data</c> and <c>included</c> from every page.
    /// </summary>
    public GetFolderContentResponse.Root GetFolderContents(string projectId, string folderId, CancellationToken cancellationToken = default)
    {
        var encodedFolderId = WebUtility.UrlEncode(folderId);
        var firstUrl = new Uri($"data/v1/projects/{projectId}/folders/{encodedFolderId}/contents", UriKind.Relative);

        var first = GetFolderContentsPage(firstUrl, cancellationToken);
        var data = new List<GetFolderContentResponse.Data>(first.Data ?? []);
        var included = new List<GetFolderContentResponse.Included>(first.Included ?? []);

        var visited = new HashSet<string>(StringComparer.Ordinal);
        var next = first.Links?.Next?.Href;
        var pages = 1;

        while (!string.IsNullOrWhiteSpace(next))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!visited.Add(next!) || pages >= MaxFolderPages)
                throw new AccRequestException("Autodesk Docs kept returning more pages for the folder. Try again later, or use a folder with fewer items.");

            var page = GetFolderContentsPage(ToNextPageUri(next!), cancellationToken);
            pages++;

            data.AddRange(page.Data ?? []);
            included.AddRange(page.Included ?? []);
            next = page.Links?.Next?.Href;
        }

        return first with { Data = data, Included = included };
    }

    public GetTopFoldersResponse.Root GetTopFolders(string hubId, string projectId, CancellationToken cancellationToken = default)
    {
        RequestResult<GetTopFoldersResponse.Root> response;
        try
        {
            response = RunOffUiThread(() => _client.GetAsJsonAsync<GetTopFoldersResponse.Root>($"project/v1/hubs/{hubId}/projects/{projectId}/topFolders", cancellationToken));
        }
        catch (HttpRequestException e)
        {
            throw new AccRequestException(NoConnectionMessage, e);
        }
        // HttpClient reports a timeout as TaskCanceledException. Only a cancel through our token is a user cancel.
        catch (TaskCanceledException e) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AccRequestException(TimeoutMessage, e);
        }

        return response.GetResult("the project folders", "check that your Autodesk account has access to the project");
    }

    private GetFolderContentResponse.Root GetFolderContentsPage(Uri url, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);

        HttpResponseMessage response;
        try
        {
            response = RunOffUiThread(() => _client.SendAsync(request, cancellationToken));
        }
        catch (HttpRequestException e)
        {
            throw new AccRequestException(NoConnectionMessage, e);
        }
        // HttpClient reports a timeout as TaskCanceledException. Only a cancel through our token is a user cancel.
        catch (TaskCanceledException e) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AccRequestException(TimeoutMessage, e);
        }

        using (response)
        {
            string json;
            try
            {
                json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            }
            catch (HttpRequestException e)
            {
                throw new AccRequestException(NoConnectionMessage, e);
            }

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

    /// <summary>
    /// Autodesk Docs returns absolute next links. Only HTTPS links to an Autodesk host are followed,
    /// because the request carries the user's Autodesk sign-in.
    /// </summary>
    internal static Uri ToNextPageUri(string href)
    {
        if (!Uri.TryCreate(href, UriKind.RelativeOrAbsolute, out var uri))
            throw UnexpectedNextLink();

        if (!uri.IsAbsoluteUri)
            return uri;

        var isAutodeskHost = uri.Host.Equals("autodesk.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith(".autodesk.com", StringComparison.OrdinalIgnoreCase);

        if (uri.Scheme != Uri.UriSchemeHttps || !isAutodeskHost)
            throw UnexpectedNextLink();

        return uri;
    }

    /// <summary>
    /// Commands run on Revit's UI thread. Blocking there on the host's async call deadlocks Revit if that call
    /// resumes on the captured UI context, so the call is started on a thread-pool thread, which has no such context.
    /// Exceptions, including a cancel, are rethrown unchanged.
    /// </summary>
    private static T RunOffUiThread<T>(Func<Task<T>> call) =>
        Task.Run(call).GetAwaiter().GetResult();

    private static AccRequestException UnexpectedNextLink() =>
        new("Autodesk Docs returned folder contents in an unexpected format. Try again later.");
}
