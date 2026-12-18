using dRofusClient.Revit;

namespace DRofusOccurenceSync.Tests;

internal static class TestUtil
{
    internal static void ClearParameters(List<AttributeRevitParameter> propertiesToSync, Element element, Document document)
    {
        using var transaction = new Transaction(document, "Clear existing parameter values before sync");
        transaction.Start();

        foreach (var propertyToSync in propertiesToSync)
        {
            using var parameter = propertyToSync.GetParameter(element);

            parameter.Set(string.Empty); // Clear existing value to ensure update occurs
        }

        transaction.Commit();
    }

    internal static void VerifyParameterValues(DRofusOccurencSyncResult syncResult, List<AttributeRevitParameter> propertiesToSync, Element element)
    {
        //Verify the parameters were actually updated in Revit(if they were updated)
        if (syncResult.Updated && syncResult.Properties.Any())
        {
            foreach (var propertyToSync in propertiesToSync)
            {
                if (syncResult.Properties.TryGetValue(propertyToSync.Id, out var expectedValue))
                {
                    using var propertyParameter = propertyToSync.GetParameter(element);
                    Assert.NotNull(propertyParameter);

                    var actualValue = propertyParameter.AsString();
                    Assert.Equal(expectedValue, actualValue);

                    Console.WriteLine($"Updated element: Property '{propertyToSync.ParameterName}' (dRofus Id: '{propertyToSync.Id}') = '{actualValue}'");
                }
            }
        }
        else
        {
            Console.WriteLine($"Element properties were already up to date");
        }
    }

}