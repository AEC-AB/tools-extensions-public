using dRofusClient;
using System.Text;
using dRofusClient.AttributeConfigurations;
using dRofusClient.Revit;
using DRofusOccurenceSync.Collectors;
using DRofusOccurenceSync.Services;

namespace DRofusOccurenceSync;

public class DRofusOccurenceSyncCommand : IRevitExtension<DRofusOccurenceSyncArgs>
{
    private readonly OccurenceIdCollector _occurenceIdCollector = new();

    public IExtensionResult Run(IRevitExtensionContext context, DRofusOccurenceSyncArgs args, CancellationToken cancellationToken)
    {
        var document = context.UIApplication.ActiveUIDocument?.Document;

        if (document is null)
            return Result.Text.Failed("No active document");

        var messages = new List<string>();

        if (args.Elements is null)
            return Result.Text.Failed($"No elements was selected");

        using var client = new dRofusClientFactory().Create(document);
        var syncService = new OccurenceSyncService(client);

        if (string.IsNullOrEmpty(args.AttributeConfiguration) && string.IsNullOrEmpty(args.OccurenceParameter))
            return Result.Text.Failed($"No occurence parameter or attribute configuration was specified. Please specify a valid occurence parameter or attribute configuration.");

        AttributeConfiguration? attributeConfiguration = null;
        List<AttributeConfigurationElement>? occurenceOptionsToUse = null;
        AttributeRevitParameter? occurenceKeyParameter = null;

        if (!string.IsNullOrEmpty(args.AttributeConfiguration))
        {

            if (int.TryParse(args.AttributeConfiguration, out var attributeConfigurationId) == false)
                throw new ArgumentException($"Attribute configuration id '{args.AttributeConfiguration}' is not a valid integer");

            attributeConfiguration = client.GetAttributeConfiguration(attributeConfigurationId, cancellationToken: cancellationToken);

            if (attributeConfiguration is null)
                return Result.Text.Failed($"Can't find attribute configuration with id {attributeConfigurationId}");

            occurenceKeyParameter = attributeConfiguration.GetDRofusKeyParameter(document);

            if (attributeConfiguration.Elements is null || attributeConfiguration.Elements.Count == 0)
                return Result.Text.Failed("Attribute configuration does not have any elements");

            // Include both ToExternalApplication and ToDrofus directions
            occurenceOptionsToUse = [.. attributeConfiguration.Elements
                .Where(x => (x.Direction == AttributeConfigurationDirection.ToExternalApplication
                   || x.Direction == AttributeConfigurationDirection.ToDrofus)
                && x.DrofusAttributeId is not null && x.ExternalAttributeId is not null)];
        }

        if (!string.IsNullOrEmpty(args.OccurenceParameter))
        {
            var occurenceKeyElement = new AttributeConfigurationElement
            {
                ExternalAttributeId = args.OccurenceParameter
            };

            occurenceKeyParameter = occurenceKeyElement.GetDRofusAttributeRevitParameter(document);
        }

        if (occurenceKeyParameter is null)
        {
            return Result.Text.Failed($"No occurence parameter was specified or found in attribute configuration. Please specify a valid occurence parameter.");
        }

        if (args.Properties is not null && args.Properties.Count != 0)
        {
            if (occurenceOptionsToUse is null)
                occurenceOptionsToUse = [];
            foreach (var property in args.Properties)
            {
                if (string.IsNullOrEmpty(property.Key) || string.IsNullOrEmpty(property.Value))
                    continue;
                occurenceOptionsToUse.Add(
          new AttributeConfigurationElement
          {
              DrofusAttributeId = property.Key,
              ExternalAttributeId = property.Value,
              ExternalAttributeLabel = property.Value
          });
            }
        }

        if (occurenceKeyParameter is null || occurenceKeyParameter.Definitions.Count == 0)
            return Result.Text.Failed("Can't find a project or shared parameter for the occurrence ID");

        if (occurenceOptionsToUse is null || occurenceOptionsToUse.Count == 0)
            return Result.Text.Failed($"No occurence options to use. Please specify a valid attribute configuration or properties.");

        _occurenceIdCollector.Initialize(messages.Add);

        var occurencesInModel = new Dictionary<int, ElementId>();

        foreach (var definition in occurenceKeyParameter.Definitions)
        {
            var occurence = _occurenceIdCollector.GetOccurenceIdMap(document, args.Elements, definition);

            foreach (var occurenceId in occurence.Keys)
            {
                if (!occurencesInModel.ContainsKey(occurenceId))
                    occurencesInModel[occurenceId] = occurence[occurenceId];
            }
        }

        if (occurencesInModel.Count == 0)
            return Result.Text.Failed("No occurences found in model");

        var attributeRevitParameters = occurenceOptionsToUse.GetDRofusAttributeRevitParameters(document);

        // Use the service to sync occurrences (now async - using GetAwaiter().GetResult() for sync context)
        var results = syncService.SyncOccurrences(document,
            occurencesInModel,
            attributeRevitParameters,
            cancellationToken).GetAwaiter().GetResult();

        if (results.Count == 0)
            return Result.Text.Succeeded("No occurences was updated");

        var message = PrintResult(results, attributeRevitParameters);

        return results.Any(x => x.Failed) ? ReturnFailed(results, message) : ReturnSucceededResult(results, message);
    }

    private static TextExtensionResult ReturnSucceededResult(List<DRofusOccurencSyncResult> results, string message)
    {
        if (string.IsNullOrEmpty(message))
            return Result.Text.Succeeded("No occurences was updated");

        return Result.Text.Succeeded(message);
    }

    private static TextExtensionResult ReturnFailed(List<DRofusOccurencSyncResult> results, string message)
    {
        var stringBuilder = new StringBuilder();

        stringBuilder.AppendLine("The following occurences failed to update:");
        stringBuilder.AppendLine(
            string.Join(Environment.NewLine, results.Where(x => x.Failed).Select(x => x.Message)));


        if (string.IsNullOrEmpty(message) == false)
        {
            stringBuilder.AppendLine(message);
        }

        return Result.Text.PartiallySucceeded(stringBuilder.ToString());
    }

    private string PrintResult(List<DRofusOccurencSyncResult> syncResults, List<AttributeRevitParameter> properties)
    {
        var result = new List<string>();

        result.Add($"Processed {syncResults.Count} items");

        // Group properties by direction
    var toRevitProperties = properties
            .Where(x => x.AttributeConfigElement.Direction == AttributeConfigurationDirection.ToExternalApplication)
.ToList();

        var toDrofusProperties = properties
       .Where(x => x.AttributeConfigElement.Direction == AttributeConfigurationDirection.ToDrofus)
          .ToList();

  if (syncResults.Where(x => x.Failed).ToList() is { } failed && failed.Any())
        {
result.Add($"*** Failed to update ({failed.Count} items) ***");

    // Filter failed results that have ToRevit properties
            var failedToRevit = failed.Where(x =>
 toRevitProperties.Any(p => x.Properties.ContainsKey(p.Id))).ToList();

            if (failedToRevit.Any())
  {
         result.Add("Direction: FROM dRofus TO Revit");
   result.Add(GetHeaders(toRevitProperties));
       result.AddRange(failedToRevit.Select(x => GetRevitItemData(x, toRevitProperties)));
            }

        // Filter failed results that have ToDrofus properties
       var failedToDrofus = failed.Where(x =>
     toDrofusProperties.Any(p => x.Properties.ContainsKey(p.Id))).ToList();

            if (failedToDrofus.Any())
            {
       result.Add("Direction: FROM Revit TO dRofus");
  result.Add(GetHeaders(toDrofusProperties));
    result.AddRange(failedToDrofus.Select(x => GetRevitItemData(x, toDrofusProperties)));
      }

   result.Add(Environment.NewLine);
        }

        if (syncResults.Where(x => !x.Failed && x.Updated).ToList() is { } success && success.Any())
        {
     result.Add($"*** Updated ({success.Count} items) ***");

     // Filter success results that have ToRevit properties
        var successToRevit = success.Where(x =>
        toRevitProperties.Any(p => x.Properties.ContainsKey(p.Id))).ToList();

     if (successToRevit.Any())
        {
       result.Add("Direction: FROM dRofus TO Revit");
                result.Add(GetHeaders(toRevitProperties));
     result.AddRange(successToRevit.Select(x => GetRevitItemData(x, toRevitProperties)));
            }

          // Filter success results that have ToDrofus properties
          var successToDrofus = success.Where(x =>
    toDrofusProperties.Any(p => x.Properties.ContainsKey(p.Id))).ToList();

            if (successToDrofus.Any())
            {
      result.Add("Direction: FROM Revit TO dRofus");
    result.Add(GetHeaders(toDrofusProperties));
              result.AddRange(successToDrofus.Select(x => GetRevitItemData(x, toDrofusProperties)));
 }

     result.Add(Environment.NewLine);
        }

    if (syncResults.Where(x => !x.Failed && !x.Updated).ToList() is { } unchanged && unchanged.Any())
        {
    result.Add($"Number of unchanged items: {unchanged.Count}");
        }

        return string.Join(Environment.NewLine, result);
    }

    private string GetHeaders(List<AttributeRevitParameter> properties)
    {
        var columns = new List<string>
        {
            "Element Id",
            "dRofus Id"
        };

        foreach (var propertyMap in properties)
            columns.Add(propertyMap.ParameterName ?? "Undefined");

        return string.Join("\t", columns);
    }

    private string GetRevitItemData(DRofusOccurencSyncResult occurence, List<AttributeRevitParameter> attributeParameters)
    {
        var columns = new List<string?>
        {
            occurence.ElementId.ToString(),
            occurence.OccurenceId.ToString()
        };

        foreach (var attributeParameter in attributeParameters)
        {
            var dRofusValue = occurence.Properties.ContainsKey(attributeParameter.Id) ?
                occurence.Properties[attributeParameter.Id] :
                null;

            columns.Add(dRofusValue);
        }

        return string.Join("\t", columns);
    }
}
