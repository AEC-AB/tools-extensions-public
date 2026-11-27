﻿using System.Text;
using ReLoadRevitLinkFrom.ACC;
using ReLoadRevitLinkFrom.Parsing;
using ReLoadRevitLinkFrom.Utils;

#if !R2022_OR_GREATER
using Autodesk.Revit.DB.ExternalService;
#endif

namespace ReLoadRevitLinkFrom;


public class ReLoadRevitLinkFromCommand : IRevitExtension<ReLoadRevitLinkFromArgs>
{
    private string? _hubId;
    private string? _projectId;
    private CancellationToken? _cancellationToken;

#if !R2022_OR_GREATER
    private static IExternalResourceServer? _bim360Server;
#endif

    public IExtensionResult Run(IRevitExtensionContext context, ReLoadRevitLinkFromArgs args, CancellationToken cancellationToken)
    {
        _cancellationToken = cancellationToken;

        var document = context.UIApplication.ActiveUIDocument?.Document;

        if (document is null)
            return Result.Text.Failed("Revit has no active model open. Open the host model and run the task again.");

        // Links are reloaded from the host model's Autodesk Docs project, so a local host model fails for every link.
        if (!document.IsModelInCloud)
            return Result.Text.Failed("The active model is not a cloud model. Open the host model from Autodesk Docs and run the task again.");

        var client = new AccClient(args.AutodeskClient!);

        try
        {
#if R2022_OR_GREATER
            ReadCloudIds(document);
#else
            _bim360Server ??= GetBim360Server();
            _projectId = args.ProjectId?.Trim();
            _hubId = args.HubId?.Trim();
#endif

            using var linkCollector = new FilteredElementCollector(document);
            var allLinks = linkCollector.OfClass(typeof(RevitLinkType)).OfType<RevitLinkType>().Where(x => LinkPassesFilter(x, args)).ToList();

            var linkReferences = GetLinkReferences(args, client, context);

            var linkLoadResults = new ReloadLinkResults();

            var linksToReplace = args.ReloadMode == ReloadMode.List ? allLinks.Where(x => args.Links.Contains(LinksAutoFillCollector.GetLinkName(x))).ToList() : allLinks;

            linkLoadResults.Links.AddRange(ReloadFromList(document, linksToReplace, linkReferences, args.UnloadLinks));

            if (!linkLoadResults.Any())
                return args.ReloadMode == ReloadMode.List
                    ? Result.Text.Failed("None of the selected links are in the model. Check the Links list.")
                    : Result.Text.Succeeded("All links are reloaded");

            return linkLoadResults;
        }
        catch (InvalidInputException invalidInput)
        {
            return Result.Text.Failed(invalidInput.Message);
        }
        catch (AccRequestException accRequest)
        {
            return Result.Text.Failed(accRequest.Message);
        }
    }

#if R2022_OR_GREATER
    /// <summary>
    /// Reads the Autodesk Docs project and hub of the host model. Revit asks Autodesk Docs for these,
    /// so an expired sign-in or a lost connection throws here.
    /// </summary>
    private void ReadCloudIds(Document document)
    {
        try
        {
            _projectId = document.GetProjectId();
            _hubId = document.GetHubId();
        }
        catch (Autodesk.Revit.Exceptions.RevitServerUnauthorizedException)
        {
            throw new InvalidInputException("Your Autodesk sign-in in Revit has expired. Sign in to Autodesk in Revit again and run the task again.");
        }
        catch (Autodesk.Revit.Exceptions.RevitServerUnauthenticatedUserException)
        {
            throw new InvalidInputException("You are not signed in to Autodesk in Revit. Sign in and run the task again.");
        }
        catch (Autodesk.Revit.Exceptions.RevitServerCommunicationException)
        {
            throw new InvalidInputException("Revit could not reach Autodesk Docs. Check your internet connection and run the task again.");
        }
    }
#endif

    private bool LinkPassesFilter(RevitLinkType revitLinkType, ReLoadRevitLinkFromArgs args)
    {
        if (!revitLinkType.IsFromLocalPath() && !args.ReLoadCloudLinks)
            return false;

        if (revitLinkType.IsNestedLink)
            return false;

        if (revitLinkType.Name.EndsWith(".ifc", StringComparison.CurrentCultureIgnoreCase))
            return false;

        return true;
    }

    private List<LinkReference> GetLinkReferences(ReLoadRevitLinkFromArgs args, AccClient client, IRevitExtensionContext context)
    {
        if (string.IsNullOrWhiteSpace(_projectId))
#if R2022_OR_GREATER
            throw new InvalidInputException("Could not read the Autodesk Docs project of the active model. Open a cloud model and run the task again.");
#else
            throw new InvalidInputException("Project ID is empty. Enter the Project ID (required for Revit 2021 and older).");
#endif

        switch (args.ReloadOption)
        {
            case ReloadOptionEnum.FolderId:
                if (string.IsNullOrWhiteSpace(args.FolderId))
                    throw new InvalidInputException("Folder ID is empty. Enter the Folder ID.");

                return GetLinkReferencesFromFolderId(args.FolderId!.Trim(), client, _projectId!, _cancellationToken ?? default);

            case ReloadOptionEnum.FolderPath:
                var folderId = GetEndFolderId(args, client);
                return GetLinkReferencesFromFolderId(folderId, client, _projectId!, _cancellationToken ?? default);

            case ReloadOptionEnum.Variable:

                var value = context.GetVariableValue("Files");

                if (value is null)
                    throw new InvalidInputException("The 'Files' variable is missing. Add a variable named 'Files' to the task.");

#if R2022_OR_GREATER
                return FilesVariableParser.Parse(value, requireItemUrn: false)
                    .Select(x => new LinkReference(x.FileName, x.ModelGuid))
                    .ToList();
#else
                return FilesVariableParser.Parse(value, requireItemUrn: true)
                    .Select(x => new LinkReference(x.FileName, x.ModelGuid, x.ItemUrn!, _projectId!))
                    .ToList();
#endif

            default:
                throw new InvalidInputException("Unknown Reload Option. Select a Reload Option in the task.");
        }
    }

    private static List<LinkReference> GetLinkReferencesFromFolderId(string folderId, AccClient client, string projectId, CancellationToken cancellationToken)
    {
        var subContents = client.GetFolderContents(projectId, folderId, cancellationToken);
        var references = (subContents.Included ?? [])
            .Where(IsValidLinkReference)
#if R2022_OR_GREATER
            .Select(x => new LinkReference(x.Attributes.DisplayName!, x.Attributes.Extension.Data.ModelGuid!.Value))
#else
            .Select(x => new LinkReference(x.Attributes.DisplayName!, x.Attributes.Extension.Data.ModelGuid!.Value, x.Attributes.Extension.Data.OriginalItemUrn!, projectId))
#endif
            .ToList();

        if (references.Count == 0)
            throw new InvalidInputException("The folder has no Revit cloud models. Check the Folder ID or Folder Path.");

        return references;
    }

    private static bool IsValidLinkReference(ACC.Responses.GetFolderContentResponse.Included included)
    {
        // Attributes, Extension and Data are non-nullable in the response records, but the JSON may omit them.
        return included.Attributes?.Extension?.Data?.ModelGuid is not null
            && included.Attributes.DisplayName is not null
#if !R2022_OR_GREATER
            && included.Attributes.Extension.Data.OriginalItemUrn is not null
#endif
            ;
    }

    private List<ReloadLinkResult> ReloadFromList(Document document, List<RevitLinkType> linksToReplace, List<LinkReference> linkReferences, bool unloadLink)
    {
        var linkLoadResults = new List<ReloadLinkResult>();

        foreach (var linkToReplace in linksToReplace)
        {
            _cancellationToken?.ThrowIfCancellationRequested();

            var linkName = LinksAutoFillCollector.GetTypeName(linkToReplace);
            var linkReference = linkReferences.Where(x => x.DisplayName == linkName).FirstOrDefault();

            if (linkReference is null)
            {
                linkLoadResults.Add(new ReloadLinkResult { LinkName = linkName, Success = false, ErrorMessage = "No model with this name in the new location. Check the file name." });
                continue;
            }

            try
            {
                var result = ReloadLink(document, linkToReplace, linkReference, unloadLink);
                var success = result == LinkLoadResultType.LinkLoaded;
                linkLoadResults.Add(new ReloadLinkResult
                {
                    LinkName = linkReference.DisplayName,
                    Success = success,
                    ErrorMessage = success ? null : DescribeLoadResult(result),
                });
            }
            // Revit API failures and the workset helper's InvalidOperationException only affect this link.
            // OperationCanceledException is not caught, so cancelling stops the whole run.
            catch (Autodesk.Revit.Exceptions.ApplicationException e)
            {
                linkLoadResults.Add(new ReloadLinkResult { LinkName = linkReference.DisplayName, Success = false, ErrorMessage = e.Message });
            }
            catch (InvalidOperationException e)
            {
                linkLoadResults.Add(new ReloadLinkResult { LinkName = linkReference.DisplayName, Success = false, ErrorMessage = e.Message });
            }
        }

        return linkLoadResults;
    }

    private static string DescribeLoadResult(LinkLoadResultType result)
    {
        return result switch
        {
            LinkLoadResultType.LinkNotFound => "Revit could not find the model in the new location. Check that it exists and that you have access to it.",
            LinkLoadResultType.LinkNotOpenable => "Revit could not open the model. Check that it is a Revit model saved in this Revit version or older.",
            LinkLoadResultType.LinkOpenAsHost => "The model is open in Revit. Close it and run the task again.",
            LinkLoadResultType.SameModelAsHost or LinkLoadResultType.SameCentralModelAsHost => "The new location points to the host model itself. Check the new location.",
            LinkLoadResultType.ExternalServerMissing => "The BIM 360 add-in is not loaded in Revit. Load it and run the task again.",
            _ => $"Revit did not load the link ({result}). Reload it in Manage Links to see why.",
        };
    }

    private string GetEndFolderId(ReLoadRevitLinkFromArgs args, AccClient client)
    {
        var segments = FolderPathParser.Split(args.FolderPath);

        if (string.IsNullOrWhiteSpace(_hubId))
#if R2022_OR_GREATER
            throw new InvalidInputException("Could not read the Autodesk Docs hub of the active model. Open a cloud model and run the task again.");
#else
            throw new InvalidInputException("Hub ID is empty. Enter the Hub ID (required with Folder Path on Revit 2021 and older).");
#endif

        var topFolders = client.GetTopFolders(_hubId!, _projectId!, _cancellationToken ?? default);
        var topFolder = (topFolders.Data ?? []).FirstOrDefault(x => FolderPathParser.NameEquals(x.Attributes?.Name, segments[0]));

        if (topFolder is null)
            throw FolderNotFound(segments, 0);

        var folderId = topFolder.Id;

        for (var i = 1; i < segments.Count; i++)
        {
            _cancellationToken?.ThrowIfCancellationRequested();

            var folderContents = client.GetFolderContents(_projectId!, folderId, _cancellationToken ?? default);
            var subFolder = (folderContents.Data ?? []).FirstOrDefault(x => x.Type == "folders" && FolderPathParser.NameEquals(x.Attributes?.Name, segments[i]));

            if (subFolder is null)
                throw FolderNotFound(segments, i);

            folderId = subFolder.Id;
        }

        return folderId;
    }

    private static InvalidInputException FolderNotFound(List<string> segments, int index)
    {
        if (index == 0)
            return new InvalidInputException($"Folder '{segments[0]}' not found in the project. Check the Folder Path; it usually starts with 'Project Files'.");

        var parent = string.Join("/", segments.Take(index));
        return new InvalidInputException($"Folder '{segments[index]}' not found in '{parent}'. Check the Folder Path.");
    }

    private LinkLoadResultType ReloadLink(Document document, RevitLinkType linkType, LinkReference linkReference, bool unloadLink)
    {
        var cloudPath = document.GetCloudModelPath();
#if R2021_OR_GREATER
        var region = cloudPath.Region;
#else
        var region = "US";
#endif
        var projectGuid = cloudPath.GetProjectGUID();
        Workset? linkWorkset = null;

        if (document.IsWorkshared)
        {
            linkWorkset = GetWorkset(document, linkType);

            if (!linkWorkset.IsOpen)
                WorksetUtils.OpenWorkset(document, linkWorkset, _cancellationToken);
        }

        var result = ReloadLink(region, projectGuid, linkReference, linkType);
        var linkFileStatus = linkType.GetLinkedFileStatus();

        if (unloadLink)
        {
            // In a workshared model only unload for this user. Unload would change the shared state for
            // everyone, so it is never called there, also not when the link is already locally unloaded.
            if (linkWorkset is not null)
            {
                if (linkFileStatus != LinkedFileStatus.LocallyUnloaded)
                    linkType.UnloadLocally(null);
            }
            else if (linkFileStatus != LinkedFileStatus.Unloaded)
            {
                linkType.Unload(null);
            }
        }

        return result;
    }

    private static Workset GetWorkset(Document document, RevitLinkType linkType)
    {
        var worksetId = linkType.WorksetId;
        var worksetTable = document.GetWorksetTable();
        return worksetTable.GetWorkset(worksetId);
    }


#if R2022_OR_GREATER
    private static LinkLoadResultType ReloadLink(string region, Guid projectGuid, LinkReference linkReference, RevitLinkType linkType)
    {
        var linkModelPath = ModelPathUtils.ConvertCloudGUIDsToCloudPath(region, projectGuid, linkReference.ModelGuid);

        var result = linkType.LoadFrom(linkModelPath, null);
        return result.LoadResult;
    }
#else
    private static LinkLoadResultType ReloadLink(string region, Guid projectGuid, LinkReference linkReference, RevitLinkType linkType)
    {
        Dictionary<string, string> Dictionary_ExternalResource = new()
        {
            {"ForgeDmItemUrn", linkReference.ItemUrn },
            {"ForgeDmProjectId", linkReference.ProjectId },
            {"LinkedModelModelId", linkReference.ModelGuid.ToString()},
            {"LinkedModelProjectId", projectGuid.ToString()},
            {"LinkedModelRegion", region }
        };

        if (_bim360Server is null)
            throw new InvalidOperationException(Bim360NotLoaded);

        using var externalResourceReference = new ExternalResourceReference(_bim360Server.GetServerId(), Dictionary_ExternalResource, string.Empty, string.Empty);
        var result = linkType.LoadFrom(externalResourceReference, null);
        return result.LoadResult;
    }

    private const string Bim360NotLoaded = "The BIM 360 add-in is not loaded in Revit. Check that it is installed and enabled, restart Revit, and run the task again.";

    private static IExternalResourceServer GetBim360Server()
    {
        if (ExternalServiceRegistry.GetService(ExternalServices.BuiltInExternalServices.ExternalResourceService) is not { } externalResourceService)
            throw new InvalidInputException(Bim360NotLoaded);

        return externalResourceService.GetRegisteredServerIds()
            .Select(externalResourceService.GetServer)
            .OfType<IExternalResourceServer>()
            .FirstOrDefault(x => x.GetName() == "BIM 360")
            ?? throw new InvalidInputException(Bim360NotLoaded);
    }
#endif
}

#if R2022_OR_GREATER
internal record LinkReference(string DisplayName, Guid ModelGuid);
#else
internal record LinkReference(string DisplayName, Guid ModelGuid, string ItemUrn, string ProjectId);
#endif

public class ReloadLinkResults : IExtensionResult
{
    public List<ReloadLinkResult> Links { get; set; } = new();
    public ExecutionResult Result
    {
        get
        {
            if (Links.All(x => !x.Success))
                return ExecutionResult.Failed;

            return Links.Any(x => !x.Success) ? ExecutionResult.PartiallySucceeded : ExecutionResult.Succeeded;
        }
        set { }
    }

    public string? AsText()
    {
        return CreateSucceededMessage(Links);
    }

    private string CreateSucceededMessage(List<ReloadLinkResult> linkLoadResults)
    {
        var loaded = linkLoadResults.Where(x => x.Success).ToList();
        var failed = linkLoadResults.Where(x => !x.Success).ToList();
        var sb = new StringBuilder();
        if (loaded.Any())
        {
            sb.AppendLine($"Successfully reloaded links:");

            foreach (var load in loaded)
                sb.AppendLine(load.LinkName);
        }
        if (failed.Any())
        {
            sb.AppendLine($"Failed to reload links:");

            foreach (var fail in failed)
                sb.AppendLine($"{fail.LinkName}: {fail.ErrorMessage}");
        }

        return sb.ToString();
    }

    internal bool Any()
    {
        return Links.Any();
    }
}

public class ReloadLinkResult
{
    public string? LinkName { get; set; }
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
}
