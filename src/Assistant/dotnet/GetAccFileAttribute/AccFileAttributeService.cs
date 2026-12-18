using System.Net.Http;
using System.Text;
using System.Text.Json;
using CW.Assistant.Extensions;

namespace GetAccFileAttribute;

public class AccFileAttributeService(IExtensionHttpClient httpClient)
{
    public async Task<JsonDocument?> FetchAttributesAsync(string projectId, string itemId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(projectId))
            throw new ArgumentException("Project ID is required.", nameof(projectId));
        if (string.IsNullOrWhiteSpace(itemId))
            throw new ArgumentException("Item ID is required.", nameof(itemId));

        var attributesUrl = $"https://developer.api.autodesk.com/bim360/docs/v1/projects/{projectId}/versions:batch-get";
        object body = new { urns = new[] { itemId } };
        var attributesMessage = new HttpRequestMessage(HttpMethod.Post, attributesUrl)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        var attributesResult = await httpClient.SendAsync(attributesMessage, cancellationToken);
        if (!attributesResult.IsSuccessStatusCode)
        {
            return null;
        }
        var attributesContent = await attributesResult.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(attributesContent))
        {
            return null;
        }
        try
        {
            return JsonDocument.Parse(attributesContent);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}