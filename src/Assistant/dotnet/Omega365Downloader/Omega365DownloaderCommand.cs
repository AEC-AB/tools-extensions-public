using System.IO;
using System.Text;
using Meziantou.Framework.Win32;
using Omega365Downloader.ApiClient;

namespace Omega365Downloader;

public record Credentials(string CompanyName, string ApiKey);
public class Omega365DownloaderCommand : IAssistantExtension<Omega365DownloaderArgs>
{
    public async Task<IExtensionResult> RunAsync(IAssistantExtensionContext context, Omega365DownloaderArgs args, CancellationToken cancellationToken)
    {
        var credentials = GetApiKey(args.ApplicationName);
        if (credentials is null)
        {
            return Result.Text.Failed("CompanyName and/or API key not found.");
        }

        if (string.IsNullOrEmpty(args.DownloadDirectory))
        {
            return Result.Text.Failed("Download directory not specified.");
        }

        if (string.IsNullOrEmpty(args.ViewName))
        {
            return Result.Text.Failed("View name not specified.");
        }

        // Create the OmegaApiClient instance
        var omegaApiClient = new OmegaApiClient(credentials.CompanyName, credentials.ApiKey);

        var customWhereClause = BuildCustomWhereClause(args.SearchCriteria);

        var searchCriteria = new OmegaSearchCriteria
        {
            ViewName = args.ViewName,
            CustomWhereClause = customWhereClause,
        };
        var searchResult = await omegaApiClient.Search.SearchFilesAsync(searchCriteria, cancellationToken);
        if (searchResult is null || searchResult.Count == 0)
        {
            return Result.Text.PartiallySucceeded("No files found.");
        }

        var result = new StringBuilder();

        // Add CSV header with all OmegaFileInfo properties plus download status columns
        result.AppendLine("Name;Id;PrimKey;FileName;FileSize;Title;FileRef;Created;Updated;Extension;Revision;Status;DownloadStatus;ErrorMessage");

        foreach (var fileInfo in searchResult)
        {
            try
            {
                string downloadStatus = "Failed";
                string errorMessage = string.Empty;

                if (string.IsNullOrEmpty(fileInfo.PrimKey))
                {
                    errorMessage = "Missing PrimKey";
                }
                else if (string.IsNullOrEmpty(fileInfo.FileName))
                {
                    errorMessage = "Missing FileName";
                }
                else
                {
                    try
                    {
                        var downloadPath = Path.Combine(args.DownloadDirectory, fileInfo.FileName);
                        await omegaApiClient.Files.DownloadFileAsync(args.ViewName, fileInfo.PrimKey, downloadPath, cancellationToken);
                        downloadStatus = "Success";
                    }
                    catch (Exception ex)
                    {
                        errorMessage = EscapeCsvField(ex.Message);
                    }
                }

                // Add a row for each file with all properties plus download status
                result.AppendLine(
                    $"{EscapeCsvField(fileInfo.Name)};" +
                    $"{fileInfo.Id};" +
                    $"{EscapeCsvField(fileInfo.PrimKey)};" +
                    $"{EscapeCsvField(fileInfo.FileName)};" +
                    $"{fileInfo.FileSize};" +
                    $"{EscapeCsvField(fileInfo.Title)};" +
                    $"{EscapeCsvField(fileInfo.FileRef)};" +
                    $"{fileInfo.Created:yyyy-MM-dd HH:mm:ss};" +
                    $"{fileInfo.Updated:yyyy-MM-dd HH:mm:ss};" +
                    $"{EscapeCsvField(fileInfo.Extension)};" +
                    $"{EscapeCsvField(fileInfo.Revision)};" +
                    $"{EscapeCsvField(fileInfo.Status)};" +
                    $"{downloadStatus};" +
                    $"{errorMessage}");
            }
            catch (Exception ex)
            {
                // Handle any unexpected errors during processing of individual files
                result.AppendLine(
                    $"{EscapeCsvField(fileInfo.Name)};;;;;;;;;;;;;;Failed;{EscapeCsvField(ex.Message)}");
            }
        }

        // Return a result with the message
        return Result.Text.Succeeded(result.ToString());
    }

    private static string EscapeCsvField(string? field)
    {
        if (string.IsNullOrEmpty(field))
        {
            return string.Empty;
        }

        // If the field contains semicolons, quotes, or newlines, wrap it in quotes and escape any quotes
        if (field.Contains(';') || field.Contains('"') || field.Contains('\n') || field.Contains('\r'))
        {
            return $"\"{field.Replace("\"", "\"\"")}\"";
        }

        return field;
    }

    private static string BuildCustomWhereClause(Dictionary<string, string> searchCriteria)
    {
        var filter = new StringBuilder();
        foreach (var (value, columnName) in searchCriteria)
        {
            if (filter.Length > 0)
            {
                filter.Append(" AND ");
            }
            if (value?.ToLowerInvariant() == "null")
            {
                filter.Append($"{columnName} IS NULL");
                continue;
            }
            filter.Append($"{columnName} LIKE '%{value}%'");
        }
        return filter.ToString();
    }


    private static Credentials? GetApiKey(string applicationName)
    {
#pragma warning disable CA1416 // Validate platform compatibility
        var creds = CredentialManager.ReadCredential(applicationName);
#pragma warning restore CA1416 // Validate platform compatibility
        if (!string.IsNullOrEmpty(creds?.UserName) && !string.IsNullOrEmpty(creds?.Password))
        {
            return new Credentials(creds.UserName, creds.Password);
        }

        return null;
    }

}