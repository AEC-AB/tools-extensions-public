using dRofusClient;
using dRofusClient.Occurrences;
using dRofusClient.Revit;
using dRofusClient.AttributeConfigurations;
using CW.Assistant.Extensions.Revit.Extensions;
using System.Globalization;

namespace DRofusOccurenceSync.Services;

/// <summary>
/// Service for syncing dRofus occurrence data bidirectionally between Revit and dRofus.
/// </summary>
/// <remarks>
/// Initializes a new instance of the OccurenceSyncService.
/// </remarks>
/// <param name="client">The dRofus client</param>
public class OccurenceSyncService(IdRofusClient client)
{
    private const string CurrentDateTimeAttribute = "current-datetime-fromrevit";
    private const string CurrentDateAttribute = "current-date-fromrevit";

    /// <summary>
    /// Syncs dRofus occurrence data bidirectionally between Revit and dRofus based on occurrence IDs.
    /// Direction is determined by AttributeConfigurationDirection:
    /// - ToExternalApplication: Syncs FROM dRofus TO Revit
    /// - ToDrofus: Syncs FROM Revit TO dRofus
    /// </summary>
    /// <param name="document">The Revit document</param>
    /// <param name="occurencesInModel">Dictionary mapping occurrence IDs to element IDs</param>
    /// <param name="propertiesToSync">List of properties to sync</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>List of sync results</returns>
    public async Task<List<DRofusOccurencSyncResult>> SyncOccurrences(
        Document document,
        Dictionary<int, ElementId> occurencesInModel,
        List<AttributeRevitParameter> propertiesToSync,
        CancellationToken cancellationToken)
    {
        var results = new List<DRofusOccurencSyncResult>();
        var syncTime = DateTimeOffset.Now;
        var syncTimestamp = syncTime.ToString("dd.MM.yyyy HH:mm:ss zzz", CultureInfo.InvariantCulture);
        var syncDate = syncTime.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

        // Separate properties by direction
        var toRevitProperties = propertiesToSync
        .Where(x => x.AttributeConfigElement.Direction == AttributeConfigurationDirection.ToExternalApplication)
     .ToList();

        var toDrofusProperties = propertiesToSync
      .Where(x => x.AttributeConfigElement.Direction == AttributeConfigurationDirection.ToDrofus)
      .ToList();

        // Sync FROM dRofus TO Revit if there are ToExternalApplication properties
        if (toRevitProperties.Any())
        {
            using (var group = new TransactionGroup(document, "Update Revit from dRofus"))
            {
                group.Start();

                // Batch the occurence IDs to avoid too long URI
                const int batchSize = 100;
                var occurenceIdBatches = BatchOccurrenceIds(occurencesInModel.Keys, batchSize);

                foreach (var batchIds in occurenceIdBatches)
                {
                    using (var transaction = new Transaction(document, $"Update Revit from dRofus (batch)"))
                    {
                        transaction.Start();

                        var batchResults = SyncOccurrenceBatchFromDRofus(
                    document,
                            occurencesInModel,
                               toRevitProperties,
                           batchIds,
                   cancellationToken);

                        results.AddRange(batchResults);

                        transaction.Commit();
                    }
                }

                group.Assimilate();
            }
        }

        // Sync FROM Revit TO dRofus if there are ToDrofus properties
        if (toDrofusProperties.Any())
        {
            var toDrofusResults = await SyncOccurrenceBatchToDRofus(
                   document,
                occurencesInModel,
                  toDrofusProperties,
                    syncTimestamp,
                    syncDate,
                    cancellationToken);

            results.AddRange(toDrofusResults);
        }

        return results;
    }

    private List<List<int>> BatchOccurrenceIds(IEnumerable<int> occurenceIds, int batchSize)
    {
        var batches = new List<List<int>>();
        var currentBatch = new List<int>(batchSize);

        foreach (var id in occurenceIds)
        {
            currentBatch.Add(id);
            if (currentBatch.Count == batchSize)
            {
                batches.Add(currentBatch);
                currentBatch = new List<int>(batchSize);
            }
        }

        if (currentBatch.Count > 0)
            batches.Add(currentBatch);

        return batches;
    }

    private List<DRofusOccurencSyncResult> SyncOccurrenceBatchFromDRofus(
      Document document,
      Dictionary<int, ElementId> occurencesInModel,
        List<AttributeRevitParameter> propertiesToSync,
   List<int> batchIds,
        CancellationToken cancellationToken)
    {
        var results = new List<DRofusOccurencSyncResult>();

        var listQuery = Query.List()
            .Select(Occurence.IdField)
      .Select(propertiesToSync.Select(x => x.Id))
         .Filter(Filter.In(Occurence.IdField, batchIds));

        var occurencesInDrofus = client.GetOccurrences(listQuery, cancellationToken);
        var occurencesInDrofusDict = occurencesInDrofus
              .Where(x => x.Id != null)
              .ToDictionary(x => x.Id!.Value);

        foreach (var occurenceId in batchIds)
        {
            if (!occurencesInModel.TryGetValue(occurenceId, out var elementId))
                continue;

            using var element = document.GetElement(elementId);
            occurencesInDrofusDict.TryGetValue(occurenceId, out var dRofusItem);

            var result = new DRofusOccurencSyncResult(element.Id, occurenceId, dRofusItem);

            if (dRofusItem == null)
            {
                result.Failed = true;
                result.Message = $"No matching dRofus occurrence found for Id {occurenceId}";
                results.Add(result);
                continue;
            }

            UpdateElementParametersFromDRofus(element, dRofusItem, propertiesToSync, result);
            results.Add(result);
        }

        return results;
    }

    private async Task<List<DRofusOccurencSyncResult>> SyncOccurrenceBatchToDRofus(
        Document document,
        Dictionary<int, ElementId> occurencesInModel,
        List<AttributeRevitParameter> propertiesToSync,
        string syncTimestamp,
        string syncDate,
        CancellationToken cancellationToken)
    {
        var results = new List<DRofusOccurencSyncResult>();
        var relatedParameters = new Dictionary<string, AttributeRevitParameter>(StringComparer.OrdinalIgnoreCase);

        foreach (var kvp in occurencesInModel)
        {
            var occurenceId = kvp.Key;
            var elementId = kvp.Value;
            using var element = document.GetElement(elementId);

            try
            {
                // Read parameter values from Revit element
                var occurenceToUpdate = new Occurence
                {
                    Id = occurenceId,
                    AdditionalProperties = new Dictionary<string, object>()
                };

                var propertyValues = new Dictionary<string, string?>();

                foreach (var property in propertiesToSync)
                {
                    try
                    {
                        var value = GetSourceValue(document, element, property, syncTimestamp, syncDate, relatedParameters);
                        if (value != null)
                        {
                            occurenceToUpdate.AdditionalProperties[property.Id] = value;
                            propertyValues[property.Id] = value;
                        }
                    }
                    catch (InvalidOperationException)
                    {
                        // Parameter not found on element, skip it
                        continue;
                    }
                }

                if (occurenceToUpdate.AdditionalProperties.Any())
                {
                    // Update dRofus occurrence
                    var updatedOccurence = client.UpdateOccurrence(occurenceToUpdate, cancellationToken);

                    // Create result with updated occurrence
                    var result = new DRofusOccurencSyncResult(element.Id, occurenceId, updatedOccurence)
                    {
                        Updated = true
                    };

                    // Add properties to the result
                    foreach (var property in propertyValues)
                    {
                        result.Properties[property.Key] = property.Value;
                    }

                    results.Add(result);
                }
                else
                {
                    // No properties to update
                    var result = new DRofusOccurencSyncResult(element.Id, occurenceId, null)
                    {
                        Updated = false
                    };
                    results.Add(result);
                }
            }
            catch (Exception e)
            {
                var result = new DRofusOccurencSyncResult(element.Id, occurenceId, null)
                {
                    Failed = true,
                    Message = $"Failed to update dRofus occurrence {occurenceId}: {e.Message}"
                };
                results.Add(result);
            }
        }

        return results;
    }

    private static string? GetSourceValue(Document document, Element element,
        AttributeRevitParameter property, string syncTimestamp, string syncDate,
        Dictionary<string, AttributeRevitParameter> relatedParameters)
    {
        var sourceId = property.AttributeConfigElement.ExternalAttributeId;
        if (string.Equals(sourceId, CurrentDateTimeAttribute, StringComparison.OrdinalIgnoreCase))
            return syncTimestamp;
        if (string.Equals(sourceId, CurrentDateAttribute, StringComparison.OrdinalIgnoreCase))
            return syncDate;

        if (TryGetRelatedSource(element, sourceId, out var relatedElement, out var parameterId))
        {
            if (relatedElement is null)
                return null;

            return GetRelatedValue(document, relatedElement, parameterId, property.Id, relatedParameters);
        }

        using var elementParameter = GetParameterOrNull(property, element);
        if (elementParameter is not null)
            return elementParameter.GetParameterValueOrNull();

        using var projectParameter = GetParameterOrNull(property, document.ProjectInformation);
        return projectParameter?.GetParameterValueOrNull();
    }

    private static string? GetRelatedValue(Document document, Element relatedElement,
        string parameterId, string drofusAttributeId,
        Dictionary<string, AttributeRevitParameter> relatedParameters)
    {
        if (string.Equals(parameterId, "REVIT_FAMILYSYMBOL_CATEGORY_NAME", StringComparison.OrdinalIgnoreCase))
            return relatedElement.Category?.Name;

        if (relatedElement is Autodesk.Revit.DB.Mechanical.Space space)
        {
            if (string.Equals(parameterId, "BuiltInParameter.ROOM_NAME", StringComparison.OrdinalIgnoreCase))
                return space.Name;
            if (string.Equals(parameterId, "BuiltInParameter.ROOM_NUMBER", StringComparison.OrdinalIgnoreCase))
                return space.Number;
        }

        if (!relatedParameters.TryGetValue(parameterId, out var relatedParameter))
        {
            var configuration = new AttributeConfigurationElement
            {
                DrofusAttributeId = drofusAttributeId,
                ExternalAttributeId = parameterId
            };
            relatedParameter = configuration.GetDRofusAttributeRevitParameter(document);
            relatedParameters.Add(parameterId, relatedParameter);
        }

        using var parameter = GetParameterOrNull(relatedParameter, relatedElement);
        return parameter?.GetParameterValueOrNull();
    }

    private static bool TryGetRelatedSource(Element element, string? sourceId,
        out Element? relatedElement, out string parameterId)
    {
        relatedElement = null;
        parameterId = string.Empty;
        if (sourceId is null)
            return false;

        var instance = element as FamilyInstance;
        if (TryStripPrefix(sourceId, "symbol_", out parameterId))
            relatedElement = instance?.Symbol ?? GetElementType(element);
        else if (TryStripPrefix(sourceId, "host_type_", out parameterId))
            relatedElement = instance?.Host is { } host ? GetElementType(host) : null;
        else if (TryStripPrefix(sourceId, "host_", out parameterId))
            relatedElement = instance?.Host;
        else if (TryStripPrefix(sourceId, "super_type_", out parameterId))
            relatedElement = GetSuperComponent(instance) is { } super ? GetElementType(super) : null;
        else if (TryStripPrefix(sourceId, "super_instance_", out parameterId))
            relatedElement = GetSuperComponent(instance);
        else if (TryStripPrefix(sourceId, "from_room_", out parameterId))
            relatedElement = GetRoomOrSpace(instance, fromRoom: true);
        else if (TryStripPrefix(sourceId, "to_room_", out parameterId))
            relatedElement = GetRoomOrSpace(instance, fromRoom: false);
        else
            return false;

        return true;
    }

    private static bool TryStripPrefix(string sourceId, string prefix, out string parameterId)
    {
        if (sourceId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            parameterId = sourceId.Substring(prefix.Length);
            return true;
        }

        parameterId = string.Empty;
        return false;
    }

    private static Element? GetElementType(Element element)
    {
        var typeId = element.GetTypeId();
        return typeId == ElementId.InvalidElementId ? null : element.Document.GetElement(typeId);
    }

    private static Element? GetSuperComponent(FamilyInstance? instance)
    {
        if (instance?.SuperComponent is { } super)
            return super;

        if (instance?.MEPModel is not { } mepModel)
            return null;

        var equipment = mepModel.GetElectricalSystems()
            .Select(system => system.BaseEquipment)
            .Concat(mepModel.ConnectorManager?.Connectors
                .Cast<Autodesk.Revit.DB.Connector>()
                .Select(connector => connector.MEPSystem?.BaseEquipment)
                ?? Enumerable.Empty<FamilyInstance?>())
            .OfType<FamilyInstance>()
            .GroupBy(element => element.Id)
            .Select(group => group.First())
            .Take(2)
            .ToList();
        return equipment.Count == 1 ? equipment[0] : null;
    }

    private static Element? GetRoomOrSpace(FamilyInstance? instance, bool fromRoom)
    {
        if (instance is null)
            return null;

        var categoryId = instance.Category?.Id;
        var isDoorOrWindow = categoryId == new ElementId(BuiltInCategory.OST_Doors)
            || categoryId == new ElementId(BuiltInCategory.OST_Windows);

        if (!isDoorOrWindow)
            return fromRoom ? null : instance.Room ?? (Element?)GetSpaceAtInstancePoint(instance);

        var room = fromRoom ? instance.FromRoom : instance.ToRoom;
        if (room is not null)
            return room;

        if (instance.HasSpatialElementFromToCalculationPoints)
        {
            var points = instance.GetSpatialElementFromToCalculationPoints();
            if (points.Count >= 2)
            {
                var position = points[fromRoom ? 0 : 1];
                var space = instance.Document.GetSpaceAtPoint(position);
                if (space is not null)
                    return space;
            }
        }

        return GetSpaceAcrossDoor(instance, fromRoom) ?? (fromRoom ? null : instance.Space);
    }

    private static Autodesk.Revit.DB.Mechanical.Space? GetSpaceAtInstancePoint(FamilyInstance instance)
    {
        if (instance.Space is { } space)
            return space;

        var point = instance.HasSpatialElementCalculationPoint
            ? instance.GetSpatialElementCalculationPoint()
            : (instance.Location as LocationPoint)?.Point;
        return point is null ? null : instance.Document.GetSpaceAtPoint(point);
    }

    private static Autodesk.Revit.DB.Mechanical.Space? GetSpaceAcrossDoor(FamilyInstance instance, bool fromRoom)
    {
        var otherRoom = fromRoom ? instance.ToRoom : instance.FromRoom;
        if (otherRoom is null || instance.Location is not LocationPoint location)
            return null;

        var direction = instance.FacingOrientation;
        for (var distance = 1.0; distance <= 8.0; distance *= 2)
        {
            var positive = location.Point + distance * direction;
            var negative = location.Point - distance * direction;
            var positiveRoom = instance.Document.GetRoomAtPoint(positive);
            var negativeRoom = instance.Document.GetRoomAtPoint(negative);

            if (positiveRoom?.Id == otherRoom.Id && negativeRoom?.Id != otherRoom.Id
                && instance.Document.GetSpaceAtPoint(negative) is { } negativeSpace)
                return negativeSpace;
            if (negativeRoom?.Id == otherRoom.Id && positiveRoom?.Id != otherRoom.Id
                && instance.Document.GetSpaceAtPoint(positive) is { } positiveSpace)
                return positiveSpace;
        }

        return null;
    }

    private static Parameter? GetParameterOrNull(AttributeRevitParameter property, Element element)
    {
        try
        {
            return property.GetParameter(element);
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private void UpdateElementParametersFromDRofus(
        Element element,
   Occurence dRofusOccurrence,
        List<AttributeRevitParameter> attributeConfigs,
  DRofusOccurencSyncResult result)
    {
        try
        {
            foreach (var attributeConfig in attributeConfigs)
            {
                using var parameter = attributeConfig.GetParameter(element);

                if (parameter is null)
                    continue;

                var newValue = dRofusOccurrence.GetProperty<string>(attributeConfig.Id);
                var oldValue = parameter.GetParameterValueOrNull();

                if (newValue != oldValue)
                {
                    if (parameter.SetValue(newValue))
                    {
                        result.Properties.Add(attributeConfig.Id, newValue);
                        result.Updated = true;
                    }
                }
            }
        }
        catch (Exception e)
        {
            result.Failed = true;
            result.Message = e.Message;
        }
    }
}
