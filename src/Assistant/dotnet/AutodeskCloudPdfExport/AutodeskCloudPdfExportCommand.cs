
using static AutodeskCloudPdfExport.AutodeskClient;

namespace AutodeskCloudPdfExport;

public class AutodeskCloudPdfExportCommand : IAssistantExtension<AutodeskCloudPdfExportArgs>
{
    public async Task<IExtensionResult> RunAsync(IAssistantExtensionContext context, AutodeskCloudPdfExportArgs args, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(args.ProjectId) || string.IsNullOrEmpty(args.FileId) || string.IsNullOrEmpty(args.SavePath))
        {
            return Result.Text.Failed("ProjectId and FileId are required.");
        }

        var projectId = new AutodeskProjectId(args.ProjectId);
        var exportJobOptions = CreateExportJobOptions(args);

        var client = new AutodeskClient(args.HttpClient);
        return await Execute(args.SavePath, projectId, args.FileId, client, exportJobOptions, cancellationToken);
    }

    private static ExportJobOptions CreateExportJobOptions(AutodeskCloudPdfExportArgs args)
    {
        return new ExportJobOptions(
            new ExportJobStandardMarkups(args.IncludePublishedStandardMarkups, args.IncludeUnpublishedStandardMarkups, args.IncludeMarkupLinks),
            new ExportJobIssueMarkups(args.IncludePublishedIssueMarkups, args.IncludeUnpublishedIssueMarkups),
            new ExportJobPhotoMarkups(args.IncludePublishedPhotoMarkups, args.IncludeUnpublishedPhotoMarkups)
        );
    }


    private static async Task<IExtensionResult> Execute(string savePath, AutodeskProjectId projectId, string fileId, AutodeskClient client, ExportJobOptions exportJobOptions, CancellationToken cancellationToken)
    {
        var exportJob = await CreateExportJob(projectId, fileId, client, exportJobOptions, cancellationToken);

        exportJob = await WaitForExportToFinish(projectId.AccId, client, exportJob, cancellationToken);

        if (exportJob.Status != "successful")
        {
            return Result.Text.Failed($"Export failed. Autodesk Error Code: {exportJob.Result?.Error?.Code}. Details: {exportJob.Result?.Error?.Detail ?? "Export job failed."}");
        }

        await client.DownloadFileAsync(exportJob.Result?.Output.SignedUrl, savePath, cancellationToken);


        var message = $"File downloaded to {savePath}";


        // Return a result with the message

        return Result.Text.Succeeded(message);
    }


    private static async Task<ExportJobResponse> WaitForExportToFinish(string projectId, AutodeskClient client, ExportJobResponse exportJob, CancellationToken cancellationToken)
    {
        while (exportJob.Status == "processing")
        {
            await Task.Delay(10000, cancellationToken);
            exportJob = await client.GetExportJobAsync(projectId, exportJob.Id, cancellationToken);
        }

        return exportJob;
    }


    private static async Task<ExportJobResponse> CreateExportJob(AutodeskProjectId projectId, string fileId, AutodeskClient client, ExportJobOptions exportJobOptions, CancellationToken cancellationToken)
    {
        var version = await client.GetLatestVersionAsync(projectId.DataManagementId, fileId);

        var exportJob = await client.CreateExportJobAsync(projectId.AccId, version, exportJobOptions, cancellationToken);
        return exportJob;
    }

}