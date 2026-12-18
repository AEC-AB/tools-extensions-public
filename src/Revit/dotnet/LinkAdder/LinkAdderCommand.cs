
using System.IO;
using Autodesk.Revit.UI.Events;
using LinkAdder.ACC;
using LinkAdder.ACC.GetFileMetaData;

namespace LinkAdder;

public class LinkAdderCommand : IRevitExtension<LinkAdderArgs>
{
    private const string StopOperationDialogId = "TaskDialog_Stop_Operation";

    public IExtensionResult Run(IRevitExtensionContext context, LinkAdderArgs args, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = context.UIApplication.ActiveUIDocument?.Document;

        if (document is null)
            return Result.Text.Failed("Revit has no active model open");

        ILinkLoader loader;

        if (args.ItemId?.StartsWith("urn:") == true && args.ProjectId?.StartsWith("b.") == true)
        {
            var client = new AccClient(args.AutodeskClient);
            var metaData = client.GetFileMetaData(args.ProjectId, args.ItemId);
            if (metaData is null || metaData.Included.Count == 0)
                return Result.Text.Failed("Could not fetch the file metadata from ACC");

            var included = metaData.Included.First();
            var modelData = included.Attributes.Extension.Data;
            if (Guid.TryParse(modelData.ModelGuid, out var modelGuid) && Guid.TryParse(modelData.ProjectGuid, out var projectGuid))
                loader = new AccLinkLoader(document, args, projectGuid, modelGuid);
            else
                return Result.Text.Failed($"Could not fetch the Model GUID for the revit model");
        }
        else if (File.Exists(args.Path))
            loader = new LocalLinkLoader(document, args);
        else
            return Result.Text.Failed($"Could not find a model at {args.Path}");

        var name = loader.GetLinkName();

        var loadedLinks = GetLoadedLinks(document);
        if (loader.IsAlreadyLoaded(loadedLinks))
            return Result.Text.PartiallySucceeded($"A link named {name} is already loaded");

        var sharedLocationName = args.SharedLocationName?.Trim();
        var sharedLocation = GetSharedLocation(document, args.Placement, sharedLocationName);
        if (args.Placement == Placement.SharedCoordinates &&
            !string.IsNullOrWhiteSpace(sharedLocationName) &&
            sharedLocation is null)
        {
            return Result.Text.Failed($"Could not find a project location named {sharedLocationName}");
        }

        EventHandler<DialogBoxShowingEventArgs> dialogHandler = (_, eventArgs) =>
        {
            if (!cancellationToken.IsCancellationRequested &&
                string.Equals(eventArgs.DialogId, StopOperationDialogId, StringComparison.Ordinal))
            {
                eventArgs.OverrideResult((int)TaskDialogResult.No);
            }
        };

        context.UIApplication.DialogBoxShowing += dialogHandler;
        try
        {
            using var transaction = new Transaction(document, "LinkAdder");
            transaction.Start();

            if (sharedLocation is not null &&
                !document.ActiveProjectLocation.Id.Equals(sharedLocation.Id))
            {
                document.ActiveProjectLocation = sharedLocation;
            }

            cancellationToken.ThrowIfCancellationRequested();
            var loadResult = loader.AddLink();
            cancellationToken.ThrowIfCancellationRequested();

            if (!LinkLoadResult.IsCodeSuccess(loadResult.LoadResult))
                return Result.Text.Failed($"Failed to load link {name}");

            using var linkType = document.GetElement(loadResult.ElementId) as RevitLinkType;
            if (linkType is null)
                return Result.Text.Failed($"Failed to load link {name}");

            if (args.Placement == Placement.SharedCoordinates)
            {
                string? placementError = GetSharedPlacementError(document, loadResult.ElementId);
                if (placementError is not null)
                    return Result.Text.Failed(placementError);
            }

            cancellationToken.ThrowIfCancellationRequested();
            RevitLinkInstance.Create(document, loadResult.ElementId, (ImportPlacement)args.Placement);
            cancellationToken.ThrowIfCancellationRequested();

            if (transaction.Commit() != TransactionStatus.Committed)
                return Result.Text.Failed($"Could not commit link {name}. Check the model's Revit warnings and retry.");

            return Result.Text.Succeeded($"Link {name} added");
        }
        finally
        {
            context.UIApplication.DialogBoxShowing -= dialogHandler;
        }
    }

    private static string? GetSharedPlacementError(Document document, ElementId linkTypeId)
    {
        // Inspect the linked document at the origin so Revit cannot open its shared-site picker.
        using SubTransaction probe = new SubTransaction(document);
        probe.Start();
        RevitLinkInstance instance = RevitLinkInstance.Create(document, linkTypeId, ImportPlacement.Origin);
        Document? linkedDocument = instance.GetLinkDocument();
        int locationCount = linkedDocument?.ProjectLocations.Cast<ProjectLocation>().Count() ?? 0;
        probe.RollBack();

        if (locationCount == 0)
            return "Could not inspect the linked model's project locations. Open the linked model in Revit, check its sites, and retry.";

        if (locationCount > 1)
        {
            return "The linked model has multiple project locations. Unattended shared-coordinate placement is blocked because Revit may open its Location and Site dialog. " +
                "Add this link manually and select the intended linked site with automatic popup closing disabled, then rerun the action. " +
                "Shared location name selects the host model's location; it does not select a site in the linked model. No link was added by this task.";
        }

        return null;
    }

    private static ProjectLocation? GetSharedLocation(Document document, Placement placement, string? locationName)
    {
        if (placement != Placement.SharedCoordinates || string.IsNullOrWhiteSpace(locationName))
            return null;

        return document.ProjectLocations
            .Cast<ProjectLocation>()
            .SingleOrDefault(location => string.Equals(location.Name, locationName, StringComparison.OrdinalIgnoreCase));
    }

    private List<RevitLinkType> GetLoadedLinks(Document document)
    {
        return new FilteredElementCollector(document)
        .OfClass(typeof(RevitLinkType))
        .OfType<RevitLinkType>()
        .ToList();
    }
}

public interface ILinkLoader
{
    bool IsAlreadyLoaded(List<RevitLinkType> loadedLinks);
    string GetLinkName();
    LinkLoadResult AddLink();

}

internal sealed class LocalLinkLoader : ILinkLoader
{
    private readonly ModelPath _path;
    private readonly Document _document;

    public LocalLinkLoader(Document document, LinkAdderArgs args)
    {
        _path = ModelPathUtils.ConvertUserVisiblePathToModelPath(args.Path);
        _document = document;
    }

    public LinkLoadResult AddLink()
    {
        var extResourceType = ExternalResourceTypes.BuiltInExternalResourceTypes.RevitLink;
        var extResourceRef = ExternalResourceReference.CreateLocalResource(_document, extResourceType, _path, PathType.Absolute);
        var linkOptions = new RevitLinkOptions(true);
        return RevitLinkType.Create(_document, extResourceRef, linkOptions);
    }

    public string GetLinkName()
    {
        return Path.GetFileNameWithoutExtension(ModelPathUtils.ConvertModelPathToUserVisiblePath(_path));
    }

    public bool IsAlreadyLoaded(List<RevitLinkType> loadedLinks)
    {
        var name = ModelPathUtils.ConvertModelPathToUserVisiblePath(_path);
        foreach (RevitLinkType linkType in loadedLinks)
        {
            if (!linkType.IsExternalFileReference())
                continue;

            var resourceReferences = linkType.GetExternalResourceReferences();
            foreach (var reference in resourceReferences)
            {
                var information = reference.Value.GetReferenceInformation();
                foreach (var info in information)
                {
                    if (info.Key != "Path")
                        continue;

                    if (name == info.Value)
                        return true;
                }
            }
        }

        return false;
    }
}

internal sealed class AccLinkLoader : ILinkLoader
{
    private readonly Document _document;
    private readonly Guid _projectGuid;
    private readonly Guid _modelGuid;
    private readonly ModelPath _path;

    public AccLinkLoader(Document document, LinkAdderArgs args, Guid projectGuid, Guid modelGuid)
    {
        _document = document;
        _projectGuid = projectGuid;
        _modelGuid = modelGuid;

#if R2020_OR_LESS
        _path = ModelPathUtils.ConvertCloudGUIDsToCloudPath(projectGuid, modelGuid);
#else
        var regionPath = args.Region == Region.EMEA ? ModelPathUtils.CloudRegionEMEA : ModelPathUtils.CloudRegionUS;
        _path = ModelPathUtils.ConvertCloudGUIDsToCloudPath(regionPath, projectGuid, modelGuid);
#endif
    }

    public string GetLinkName()
    {
        return ModelPathUtils.ConvertModelPathToUserVisiblePath(_path);
    }

    public LinkLoadResult AddLink()
    {
        var linkOptions = new RevitLinkOptions(false);
        return RevitLinkType.Create(_document, _path, linkOptions);
    }

    public bool IsAlreadyLoaded(List<RevitLinkType> loadedLinks)
    {
        bool projectIdMatches = false;
        bool modelIdMatches = false;
        foreach (RevitLinkType linkType in loadedLinks)
        {
            if (linkType.IsExternalFileReference())
                continue;

            var resourceReferences = linkType.GetExternalResourceReferences();
            foreach (var reference in resourceReferences)
            {
                var information = reference.Value.GetReferenceInformation();
                foreach (var info in information)
                {
                    if (!Guid.TryParse(info.Value, out var guid))
                        continue;

                    if (guid == _projectGuid)
                        projectIdMatches = true;
                    else if (guid == _modelGuid)
                        modelIdMatches = true;

                    if (projectIdMatches && modelIdMatches)
                        return true;
                }
            }
        }

        return false;
    }
}
