using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using dRofusClient;
using dRofusClient.AttributeConfigurations;
using dRofusClient.Occurrences;
using dRofusClient.Revit;
using DRofusOccurenceSync.Services;
using System.Diagnostics;
using System.Text.Json;

namespace DRofusOccurenceSync.Tests;

/// <summary>
/// Integration tests for dRofus Occurrence Sync functionality.
/// These tests require a Revit file with elements that have dRofus occurrence IDs.
/// </summary>
public class DRofusOccurenceSyncIntegrationTests
{
    private ElementId _elementId = new(2437129L); // TODO: Replace with actual element ID from your test model
    private const int _attributeConfigurationId = 72; // TODO: Replace with actual attribute configuration ID from dRofus

    [RevitFact(@".\resources\dRofusOccurenceSync.rvt")]
    public void GetAttributeConfigurations_ShouldReturnExpectedConfiguration(UIApplication uiApp, Document doc)
    {
        var collector = new Collectors.OccurenceAttributeConfigurationAutoFill();
        var args = new DRofusOccurenceSyncArgs();
        var configurations = collector.Get(uiApp, args);

        var selectedConfig = configurations.FirstOrDefault(x => x.Value.Equals("dRofusOccurenceSync"));
        var configId = int.Parse(selectedConfig.Key);
        Assert.Equal(_attributeConfigurationId, configId);
    }

    /// <summary>
    /// Tests syncing a single element's parameter value from dRofus database using attribute configuration.
    /// This test will:
    /// 1. Get an element by ID from the Revit model
    /// 2. Load attribute configuration from dRofus
    /// 3. Read the occurrence ID from the element
    /// 4. Fetch the value from dRofus using the service
    /// 5. Update the parameter on the element
    /// 6. Verify the value was set correctly
    /// </summary>
    /// <param name="document">The Revit document (injected by RevitTestRunner)</param>
    [RevitFact(@".\resources\dRofusOccurenceSync.rvt")]
    public async Task SyncSingleElementParameterValue_ShouldUpdateFromDRofus(Document document, CancellationToken cancellationToken)
    {
        // Arrange
        var element = document.GetElement(_elementId);

        Assert.NotNull(element);

        using var client = new dRofusClientFactory().Create(document);
        var syncService = new OccurenceSyncService(client);

        // Get attribute configuration from dRofus
        var attributeConfiguration = client.GetAttributeConfiguration(_attributeConfigurationId);
        Assert.NotNull(attributeConfiguration);
        Assert.NotNull(attributeConfiguration.Elements);
        Assert.NotEmpty(attributeConfiguration.Elements);

        // Get occurrence key parameter from configuration
        var occurenceKeyParameter = attributeConfiguration.GetDRofusKeyParameter(document);
        Assert.NotNull(occurenceKeyParameter);
        Assert.NotEmpty(occurenceKeyParameter.Definitions);

        // Get the occurrence ID from the element
        var occurenceId = occurenceKeyParameter.GetOccurenceId(element)
            ?? throw new InvalidOperationException("Failed to get occurrence ID from element");

        Assert.Equal(15318, occurenceId);

        var occurencesInModel = new Dictionary<int, ElementId>
        {
            { occurenceId, element.Id }
        };

        // Get properties to sync from configuration
        var propertiesToSync = attributeConfiguration.GetDRofusAttributeRevitParameters(document).GetToRevitParameters().ToList();

        Assert.NotEmpty(propertiesToSync);

        TestUtil.ClearParameters(propertiesToSync, element, document);

        // Act - Use the unified service to sync the element
        var result = await syncService.SyncOccurrences(document,
            occurencesInModel,
            propertiesToSync,
            cancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.NotEmpty(result);

        var syncResult = result.First(); // Get the first (and only) result since we synced one element
        Assert.NotNull(syncResult);
        Assert.False(syncResult.Failed, syncResult.Message ?? "Sync should not fail");
        Assert.True(syncResult.Updated || syncResult.Properties.Any(), "At least one property should be processed");

        TestUtil.VerifyParameterValues(syncResult, propertiesToSync, element);
    }

    /// <summary>
    /// Tests writing parameter values from Revit element to dRofus database.
    /// This test will:
    /// 1. Get an element by ID from the Revit model
    /// 2. Load attribute configuration from dRofus
    /// 3. Read the occurrence ID from the element
    /// 4. Get properties configured to sync TO dRofus (ToDrofus direction)
    /// 5. Update values in Revit
    /// 6. Use SyncOccurrences to write the values to dRofus
    /// 7. Verify the values were written to dRofus by reading them back
    /// </summary>
    [RevitFact(@".\resources\dRofusOccurenceSync.rvt")]
    public async Task WriteParameterValuesToDRofus_ShouldUpdateOccurrence(Document document, CancellationToken cancellationToken)
    {
        // Arrange
        var element = document.GetElement(_elementId);
        Assert.NotNull(element);

        using var client = new dRofusClientFactory().Create(document);
        var syncService = new OccurenceSyncService(client);

        // Get attribute configuration from dRofus
        var attributeConfiguration = client.GetAttributeConfiguration(_attributeConfigurationId, cancellationToken: cancellationToken);
        Assert.NotNull(attributeConfiguration);
        Assert.NotNull(attributeConfiguration.Elements);
        Assert.NotEmpty(attributeConfiguration.Elements);

        // Get occurrence key parameter from configuration
        var occurenceKeyParameter = attributeConfiguration.GetDRofusKeyParameter(document);
        Assert.NotNull(occurenceKeyParameter);
        Assert.NotEmpty(occurenceKeyParameter.Definitions);

        // Get the occurrence ID from the element
        var occurenceId = occurenceKeyParameter.GetOccurenceId(element)
            ?? throw new InvalidOperationException("Failed to get occurrence ID from element");

        Assert.Equal(15318, occurenceId);

        var occurencesInModel = new Dictionary<int, ElementId>
          {
             { occurenceId, element.Id }
            };

        // Get ALL properties from configuration (both ToRevit and ToDrofus)
        var allProperties = attributeConfiguration.GetDRofusAttributeRevitParameters(document).ToList();

        // Filter to only ToDrofus properties
        var propertiesToWriteToDRofus = allProperties
            .Where(x => x.AttributeConfigElement.Direction == AttributeConfigurationDirection.ToDrofus)
            .ToList();

        Assert.NotEmpty(propertiesToWriteToDRofus);

        // Set test values in Revit parameters
        var testValues = new Dictionary<string, string>();
        var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

        ResetDrofusParameters(client, occurencesInModel, propertiesToWriteToDRofus);

        SetTestParameterValues(document, element, propertiesToWriteToDRofus, testValues, timestamp);

        Assert.NotEmpty(testValues);

        // Act - Use the unified service to sync from Revit to dRofus
        var syncResults = await syncService.SyncOccurrences(
            document,
            occurencesInModel,
            propertiesToWriteToDRofus,
            cancellationToken);

        // Assert - Verify sync was successful
        Assert.NotNull(syncResults);
        Assert.NotEmpty(syncResults);

        var syncResult = syncResults.First();
        Assert.NotNull(syncResult);
        Assert.False(syncResult.Failed, syncResult.Message ?? "Sync to dRofus should not fail");
        Assert.True(syncResult.Updated, "At least one property should be updated in dRofus");
        Assert.NotEmpty(syncResult.Properties);

        // Verify values were written to dRofus by reading them back
        var query = Query.List()
            .Select(Occurence.IdField)
            .Select(testValues.Keys)
            .Filter(Filter.Eq(Occurence.IdField, occurenceId));

        var verifyOccurences = client.GetOccurrences(query, cancellationToken);
        var verifyOccurence = verifyOccurences.FirstOrDefault();

        Assert.NotNull(verifyOccurence);
        Assert.Equal(occurenceId, verifyOccurence.Id);

        foreach (var testValue in testValues)
        {
            var actualValue = verifyOccurence.GetProperty<string>(testValue.Key);
            Assert.Equal(testValue.Value, actualValue);
            Console.WriteLine($"Verified dRofus property '{testValue.Key}' = '{actualValue}'");
        }
    }

    private void ResetDrofusParameters(IdRofusClient client, Dictionary<int, ElementId> occurencesInModel, List<AttributeRevitParameter> propertiesToWriteToDRofus)
    {
        var statusProperty = propertiesToWriteToDRofus
            .FirstOrDefault(x => x.ParameterName.StartsWith("Statuses: FOB"));


        var boolProperty = propertiesToWriteToDRofus
            .FirstOrDefault(x => x.ParameterName.Equals("Automatikk - Undersentral - Inneolder undersentral"));


        var occurence = new Occurence { Id = occurencesInModel.Keys.First() };

        occurence.Set(statusProperty?.AttributeConfigElement?.DrofusAttributeId!, "S1");
        occurence.Set(boolProperty?.AttributeConfigElement?.DrofusAttributeId!, "False");

        var updateResult = client.UpdateOccurrence(occurence);
    }

    private static void SetTestParameterValues(Document document, Element element,
        List<AttributeRevitParameter> propertiesToWriteToDRofus, Dictionary<string, string> testValues, string timestamp)
    {
        using var transaction = new Transaction(document, "Set test values in Revit parameters");

        transaction.Start();

        foreach (var propertyToWrite in propertiesToWriteToDRofus)
        {
            using var parameter = propertyToWrite.GetParameter(element);

            if (parameter != null && !parameter.IsReadOnly)
            {
                var testValue = $"Test_{propertyToWrite.ParameterName}_{timestamp}";

                if (parameter.Definition.Name.StartsWith("Statuses:"))
                {
                    testValue = "S3";
                }
                else if (parameter.Definition.Name.Equals("Automatikk - Undersentral - Inneolder undersentral"))
                {
                    parameter.Set(1);
                    testValues[propertyToWrite.Id] = "True";
                    Debugger.Log(0, "Test", $"Set Revit parameter '{propertyToWrite.ParameterName}' to 'True'");
                    continue;
                }

                if (parameter.Set(testValue))
                {
                    testValues[propertyToWrite.Id] = testValue;
                    Debugger.Log(0, "Test", $"Set Revit parameter '{propertyToWrite.ParameterName}' to '{testValue}'");
                }
            }
        }

        transaction.Commit();
    }
}
