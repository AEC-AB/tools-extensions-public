using dRofusClient;
using dRofusClient.AttributeConfigurations;

namespace DRofusOccurenceSync.Collectors;

public class OccurenceAttributeConfigurationAutoFill : IRevitAutoFillCollector<DRofusOccurenceSyncArgs>
{
    public Dictionary<string, string> Get(UIApplication uiApplication, DRofusOccurenceSyncArgs args)
    {
        if (uiApplication.ActiveUIDocument?.Document is not Document document)
            return "No active document".ToDictionary();

        var result = new Dictionary<string, string>();

        try
        {
            var client = new dRofusClientFactory().Create(document);

            var options = Query.List().Filter(
                    Filter.And(
                        Filter.Eq("config_type", "revit-occurrence"),
                        Filter.Eq("available_to_users", true)
                    ));


            var attributeConfigurations = client.GetAttributeConfigurations(options);

            foreach (var attributeConfiguration in attributeConfigurations)
            {
                if (attributeConfiguration.Name == null)
                    continue;

                if (attributeConfiguration.Id.ToString() is not { } configId)
                    continue;

                result.Add(configId,
                    $"{attributeConfiguration.Name}{GetApplicableTo(attributeConfiguration.ApplicableTo)}");
            }

            return result;
        }
        catch (Exception ex)
        {
            return ex.Message.ToDictionary();
        }
    }

    private string GetApplicableTo(List<string>? applicableTo)
    {
        if (applicableTo == null || applicableTo.Count == 0)
            return string.Empty;

        var applicableToString = string.Join(", ", applicableTo.OfType<string>());

        return $" [{applicableToString}]";
    }
}
