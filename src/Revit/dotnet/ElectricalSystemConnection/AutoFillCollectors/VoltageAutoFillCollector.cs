using CW.Assistant.Extensions.Revit.Collectors;

namespace ElectricalSystemConnection.AutoFillCollectors;

public class VoltageAutoFillCollector : IRevitAutoFillCollector<ElectricalSystemConnectionArgs>
{
    public Dictionary<string, string> Get(UIApplication uiApplication, ElectricalSystemConnectionArgs args)
    {
        if (uiApplication.ActiveUIDocument?.Document is not { } document)
            return new List<string>
            {
                "12 V", "24 V", "230 V", "400 V",
            }.ToDictionary();

        var result = new List<string>();

        foreach (var voltageType in document.Settings.ElectricalSetting.VoltageTypes.OfType<VoltageType>().OrderBy(x => x.ActualValue))
        {
            var voltage = voltageType.ActualValue.ToString("0.## V");

            result.Add(voltage);
        }

        return result.ToDictionary();
    }
}