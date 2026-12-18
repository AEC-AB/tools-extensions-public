using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace SetLinksOnWorksetsAndPin;

public class SetLinksOnWorksetsAndPinCommand : IRevitExtension<SetLinksOnWorksetsAndPinArgs>
{
    public IExtensionResult Run(IRevitExtensionContext context, SetLinksOnWorksetsAndPinArgs args, CancellationToken cancellationToken)
    {
        var messages = new List<string>();
        // Get active document
        var document = context.UIApplication.ActiveUIDocument?.Document;

        if (document == null)
        {
            return Result.Text.Failed("No active document found");
        }

        // Get elements of category type
        var linkTypes = new FilteredElementCollector(document).WhereElementIsElementType()
            .OfCategory(BuiltInCategory.OST_RvtLinks).OfType<RevitLinkType>();



        // Start transaction
        try
        {
            using var trans = new Transaction(document, "SetLinksOnWorksetsAndPin Command");

            trans.Start();

            var results = new List<SetWorksetOnLinkResult>();

            // Loop through elements
            foreach (var linkType in linkTypes)
            {
                var worksetName = GenerateWorksetName(linkType.Name, args);
                var alternativeWorksetName = args.AlowAlternativePreAndSuff ? GenerateAlternativeWorksetName(linkType.Name, args) : null;

                if (!document.IsWorkshared) continue;

                var workset = GetWorksetByName(document, worksetName);
                if (workset is null && alternativeWorksetName is not null)
                    workset = GetWorksetByName(document, alternativeWorksetName);

                workset ??= CreateWorkset(document, worksetName);

                results.Add(SetWorksetOnLink(workset, linkType));

                var instanceLinks = GetInstanceLinks(linkType);

                foreach (var instanceLink in instanceLinks)
                {
                    var setWorksetResult = SetWorksetOnLink(workset, instanceLink);
                    setWorksetResult.IsInstance = true;
                    instanceLink.Pinned = true;
                    setWorksetResult.WasPinned = instanceLink.Pinned;

                    results.Add(setWorksetResult);
                }

                if (instanceLinks.Count() > 1)
                    messages.Add($"Duplicate instances for model {linkType.Name}");

            }

            var worksets = document.IsWorkshared ? GetWorksetsInDocument(document) : null;

            var anyEmptyWorksets = (worksets is null) ? null : CheckForEmptyWorksets(document, worksets, args);

            if (anyEmptyWorksets != null)
                messages.AddRange(anyEmptyWorksets);

            // Commit the transaction
            trans.Commit();

            var message = $"Found {linkTypes.Count()} link types, and {linkTypes.Sum(x => GetInstanceLinks(x).Count())} instances"
                          + Environment.NewLine
                          + $"Found {worksets?.Count() ?? 0} worksets in document"
                          + Environment.NewLine
                          + Environment.NewLine
                          + $"{results.Count(x => x.WorksetWasChanged && !x.IsInstance)} link types were put on seperate worksets:"
                          + Environment.NewLine
                          + string.Join(Environment.NewLine, results.Where(x => x.WorksetWasChanged && !x.IsInstance).Select(x => x.ElementName))
                          + Environment.NewLine
                          + Environment.NewLine
                          + $"{results.Count(x => x.WorksetWasChanged && x.IsInstance)} link instanses were put on seperate worksets:"
                          + Environment.NewLine
                          + string.Join(Environment.NewLine, results.Where(x => x.WorksetWasChanged && x.IsInstance).Select(x => x.ElementName));

            if (messages.Any())
            {
                message = string.Join(Environment.NewLine, messages) + Environment.NewLine + Environment.NewLine + message;
                return Result.Text.Succeeded(message);
            }

            return Result.Text.Succeeded(message);
        }
        catch (Exception exception)
        {
            return Result.Text.Failed(exception.Message);
        }
    }

    private List<Workset> GetWorksetsInDocument(Document document)
    {
        var worksetFilter = new WorksetKindFilter(WorksetKind.UserWorkset, false);

        var workset = new FilteredWorksetCollector(document).WherePasses(worksetFilter).OfType<Workset>();

        return workset.ToList();
    }

    private List<string>? CheckForEmptyWorksets(Document document, IEnumerable<Workset> worksets, SetLinksOnWorksetsAndPinArgs args)
    {
        var messages = new List<string>();

        var linkWorksets = worksets.Where(x => StartsWithLinkPrefix(x.Name, args));

        foreach (var linkWorkset in linkWorksets)
        {
            if (WorksetIsEmpty(document, linkWorkset))
            {
                messages.Add($"Workset: {MarkWorksetAsEmpty(document, linkWorkset)} is empty ");
            }
        }

        return messages.Any() ? messages : null;
    }

    private string MarkWorksetAsEmpty(Document document, Workset linkWorkset)
    {
        var worksetName = linkWorkset.Name;
        if (worksetName.StartsWith("(empty)")) return worksetName;

        worksetName = $"(empty) {worksetName}";

        if (!WorksetTable.IsWorksetNameUnique(document, worksetName)) return worksetName;

        WorksetTable.RenameWorkset(document, linkWorkset.Id, worksetName);

        return worksetName;
    }

    private bool WorksetIsEmpty(Document document, Workset linkWorkset)
    {
        var result = new FilteredElementCollector(document).WhereElementIsNotElementType()
            .WherePasses(GetWorksetFilter(linkWorkset.Id.IntegerValue)).Any();

        return !result;
    }

    private ElementFilter GetWorksetFilter(int worksetId)
    {
        var worksetParameter = new ElementId(BuiltInParameter.ELEM_PARTITION_PARAM);

        var provider = new ParameterValueProvider(worksetParameter);

        var evaluator = new FilterNumericEquals();

        var rule = new FilterIntegerRule(provider, evaluator, worksetId);

        return new ElementParameterFilter(rule);
    }

    private bool StartsWithLinkPrefix(string name, SetLinksOnWorksetsAndPinArgs args)
    {
        if (name.StartsWith(args.Prefix) || name.StartsWith(args.AltPrefix) || name.StartsWith("(empty)")) return true;

        return false;
    }

    private string GenerateAlternativeWorksetName(string name, SetLinksOnWorksetsAndPinArgs args)
    {
        if (args.RemoveIFCSuffix)
            name = name.Replace(".ifc", "");

        if (args.RemoveRVTSuffix)
            name = name.Replace(".rvt", "");

        return $"{args.AltPrefix}{name}{args.AltSuffix}";
    }

    private IEnumerable<RevitLinkInstance> GetInstanceLinks(RevitLinkType linkType)
    {
        var instanceLinks = new FilteredElementCollector(linkType.Document).WhereElementIsNotElementType()
            .OfCategory(BuiltInCategory.OST_RvtLinks).OfType<RevitLinkInstance>().Where(x => x.Name.StartsWith(linkType.Name));

        return instanceLinks;
    }

    private SetWorksetOnLinkResult SetWorksetOnLink(Workset workset, Element element)
    {
        var document = element.Document;

        if (WorksetNameIsCorrect(element, workset)) return new SetWorksetOnLinkResult { WorksetIsCorrect = true, ElementName = element.Name, WorksetName = workset.Name };

        return SetElementOnWorkset(element, workset);
    }

    private SetWorksetOnLinkResult SetElementOnWorkset(Element element, Workset workset)
    {
        var worksetParameter = element.get_Parameter(BuiltInParameter.ELEM_PARTITION_PARAM);

        if (worksetParameter is null)
            throw new Exception($"Tried to set workset on element, but element {element.Name} does not have a workset parameter");

        var succeeded = worksetParameter.Set(workset.Id.IntegerValue);

        // Throw exception if workset was not set
        if (!succeeded) throw new Exception($"Tried to set workset on element, but failed to set workset on element {element.Name}");

        return new SetWorksetOnLinkResult { WorksetWasChanged = succeeded, WorksetIsCorrect = false, ElementName = element.Name, WorksetName = workset.Name };
    }

    private Workset CreateWorkset(Document document, string worksetName)
    {
        if (!WorksetTable.IsWorksetNameUnique(document, worksetName))
            throw new Exception($"Tried to create workset, but workset name {worksetName} is already created");

        return Workset.Create(document, worksetName);
    }

    private Workset? GetWorksetByName(Document document, string worksetName)
    {
        var worksets = GetWorksetsInDocument(document);

        foreach (var workset in worksets)
        {
            var found = string.Equals(workset.Name, worksetName, StringComparison.OrdinalIgnoreCase);
            if (found)
                return workset;
        }

        return null;
    }

    private bool WorksetNameIsCorrect(Element element, Workset workset)
    {
        var elementWorkset = GetElementWorkset(element);

        if (elementWorkset.Id.Equals(workset.Id)) return true;

        return false;
    }

    private Workset GetElementWorkset(Element element)
    {
        var document = element.Document;
        var worksetTable = document.GetWorksetTable();
        return worksetTable.GetWorkset(element.WorksetId);
    }

    private string GenerateWorksetName(string name, SetLinksOnWorksetsAndPinArgs args)
    {
        if (args.RemoveIFCSuffix)
            name = name.Replace(".ifc", "");

        if (args.RemoveRVTSuffix)
            name = name.Replace(".rvt", "");

        return $"{args.Prefix}{name}{args.Suffix}";
    }
}
