using CW.Assistant.Extensions.Revit.Collectors;

namespace ElectricalSystemConnection.AutoFillCollectors;

public class IndexFormatAutoFillCollector : IRevitAutoFillCollector<ElectricalSystemConnectionArgs>
{
    public Dictionary<string, string> Get(UIApplication uiApplication, ElectricalSystemConnectionArgs args)
    {
        var result = new List<string>
        {
            "0", "00", "000", "0000", "00000", "000000", "0000000", "00000000",
        };

        return result.ToDictionary();
    }
}