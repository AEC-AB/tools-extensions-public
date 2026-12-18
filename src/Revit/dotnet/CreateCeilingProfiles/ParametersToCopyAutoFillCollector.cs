
using System.Collections.Generic;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using CW.Assistant.Extensions.Revit.Extensions;

namespace CreateCeilingProfiles
{
    public partial class CreateCeilingProfilesArgs
    {
        internal class ParametersToCopyAutoFillCollector : IRevitAutoFillCollector<CreateCeilingProfilesArgs>
        {
            public Dictionary<string, string> Get(UIApplication uiApplication, CreateCeilingProfilesArgs args)
            {
                var result = new Dictionary<string, string>();
                try
                {
                    var document = uiApplication.ActiveUIDocument?.Document;
                    if (document is null) return result;

                    var hosts = new FilteredElementCollector(document).OfClass(typeof(HostObject))
                        .Where(e => e is Ceiling || e is Floor).ToList();
                    var sources = hosts.GroupBy(e => e.GetType()).Select(g => g.First())
                        .Concat(hosts.Select(h => h.GetTypeId()).Distinct().Select(document.GetElement).Where(t => t != null));
                    foreach (var parameter in sources.SelectMany(h => h.GetOrderedParameters()))
                    {
                        var uniqueId = parameter.Definition.Name;

                        if (parameter.IsShared)
                            uniqueId = parameter.GUID.ToString();
                        else if (parameter.Id.GetValue() < 0)
                            uniqueId = parameter.Id.GetValue().ToString();


                        result[uniqueId] = parameter.Definition.Name;
                    }
                }
                catch { }
                return result;
            }
        }
    }
}
