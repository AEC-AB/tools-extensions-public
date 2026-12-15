using System.Collections.Generic;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace CreateCeilingProfiles
{
    internal class ProfileCollector : IRevitAutoFillCollector<CreateCeilingProfilesArgs>
    {
        public Dictionary<string, string> Get(UIApplication uiApplication, CreateCeilingProfilesArgs args)
        {
            var result = new Dictionary<string, string> { [string.Empty] = DefaultProfile.Label };

            if (!(uiApplication.ActiveUIDocument?.Document is { } document))
                return result;

            using var collector = new FilteredElementCollector(document).WhereElementIsElementType().OfCategory(BuiltInCategory.OST_ProfileFamilies);

            using var elementIterator = collector.GetElementIterator();
            while (elementIterator.MoveNext())
            {
                using var element = elementIterator.Current;

                if (!(element is FamilySymbol profileFamilySymbol))
                    continue;

                var name = $"{profileFamilySymbol.FamilyName}: {profileFamilySymbol.Name}";

                result.Add(name, name);
            }

            return result;
        }
    }
}
