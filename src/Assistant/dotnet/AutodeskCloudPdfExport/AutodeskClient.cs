using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using CW.Assistant.Extensions;

namespace AutodeskCloudPdfExport;

public class AutodeskClient
{
    private readonly IExtensionHttpClient _httpClient;
    private readonly string _baseUrl = "https://developer.api.autodesk.com";

    public AutodeskClient(IExtensionHttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public record VersionResult(string Id, string DisplayName);
    private record VersionsResponse(List<VersionResponse> Data);
    private record VersionResponse(string Id, VersionAttributes Attributes);
    private record VersionAttributes(string DisplayName);
    public async Task<VersionResult> GetLatestVersionAsync(string projectId, string fileId)
    {
        var encodedProjectId = Uri.EscapeDataString(projectId);
        var encodedFileId = Uri.EscapeDataString(fileId);
        var url = $"{_baseUrl}/data/v1/projects/{encodedProjectId}/items/{encodedFileId}/versions";
        var message = new HttpRequestMessage(HttpMethod.Get, url);
        var response = await _httpClient.SendAsync(message);

        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync();
            throw new Exception($"Failed to get versions. Status: {response.StatusCode}, URL: {url}, Response: {errorContent}");
        }

        var versionsResponse = await response.Content.ReadFromJsonAsync<VersionsResponse>();
        var latestVersion = versionsResponse?.Data.First();
        if (latestVersion == null)
        {
            throw new Exception("No versions found.");
        }

        return new VersionResult(latestVersion.Id, latestVersion.Attributes.DisplayName);
    }

    public record ExportJobResponse(string Id, string Status, ExportJobResult? Result);
    public record ExportJobResult(ExportJobOutput Output, ExportJobError? Error);
    public record ExportJobOutput(string SignedUrl);
    public record ExportJobError(string Code, string Title, string Detail);
    public record ExportJobOptions(ExportJobStandardMarkups StandardMarkups, ExportJobIssueMarkups IssueMarkups, ExportJobPhotoMarkups PhotoMarkups);
    public record ExportJobStandardMarkups(bool IncludePublishedMarkups, bool IncludeUnpublishedMarkups, bool IncludeMarkupLinks);
    public record ExportJobIssueMarkups(bool IncludePublishedMarkups, bool IncludeUnpublishedMarkups);
    public record ExportJobPhotoMarkups(bool IncludePublishedMarkups, bool IncludeUnpublishedMarkups);
    internal async Task<ExportJobResponse> CreateExportJobAsync(string projectId, VersionResult version, ExportJobOptions options, CancellationToken cancellationToken)
    {
        var body =
        $$"""
        {
            "options": {
                "outputFileName": "{{version.DisplayName}}",
                "standardMarkups": {
                    "includePublishedMarkups": {{options.StandardMarkups.IncludePublishedMarkups.ToString().ToLower()}},
                    "includeUnpublishedMarkups": {{options.StandardMarkups.IncludeUnpublishedMarkups.ToString().ToLower()}},
                    "includeMarkupLinks": {{options.StandardMarkups.IncludeMarkupLinks.ToString().ToLower()}}
                },
                "issueMarkups": {
                    "includePublishedMarkups": {{options.IssueMarkups.IncludePublishedMarkups.ToString().ToLower()}},
                    "includeUnpublishedMarkups": {{options.IssueMarkups.IncludeUnpublishedMarkups.ToString().ToLower()}}
                },
                "photoMarkups": {
                    "includePublishedMarkups": {{options.PhotoMarkups.IncludePublishedMarkups.ToString().ToLower()}},
                    "includeUnpublishedMarkups": {{options.PhotoMarkups.IncludeUnpublishedMarkups.ToString().ToLower()}}
                }
            },
            "fileVersions": [
                "{{version.Id}}"
            ]
        }

        """;
        var url = $"{_baseUrl}/construction/files/v1/projects/{projectId}/exports";
        var message = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

        var response = await _httpClient.SendAsync(message, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new Exception($"Failed to create export job. Status: {response.StatusCode}, URL: {url}, ProjectId: {projectId}, VersionId: {version.Id}, Request Body: {body}, Response: {errorContent}");
        }

        var exportJob = await response.Content.ReadFromJsonAsync<ExportJobResponse>(cancellationToken: cancellationToken);
        return exportJob ?? throw new Exception("Export job not created.");
    }

    internal async Task<ExportJobResponse> GetExportJobAsync(string projectId, string id, CancellationToken cancellationToken)
    {
        var message = new HttpRequestMessage(HttpMethod.Get, $"{_baseUrl}/construction/files/v1/projects/{projectId}/exports/{id}");
        var response = await _httpClient.SendAsync(message, cancellationToken);
        response.EnsureSuccessStatusCode();
        var exportJob = await response.Content.ReadFromJsonAsync<ExportJobResponse>(cancellationToken: cancellationToken);
        return exportJob ?? throw new Exception("Export job not found.");
    }

    internal async Task DownloadFileAsync(string? signedUrl, string savePath, CancellationToken cancellationToken)
    {
        if (signedUrl == null)
        {
            throw new Exception("No signed URL found.");
        }

        using var unauthorizedClient = new HttpClient();
        using var message = new HttpRequestMessage(HttpMethod.Get, signedUrl);
        using var response = await unauthorizedClient.SendAsync(message, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new Exception($"Failed to download file. Status code: {response.StatusCode}. Content: {content}");
        }

        using var fs = new FileStream(savePath, FileMode.Create, FileAccess.Write, FileShare.None);
        await response.Content.CopyToAsync(fs, cancellationToken);
    }
}
