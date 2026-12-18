//-----------------------------------------------------------------------------
// ParameterAutoFillCollector.cs
//
// This file defines the input parameters for the SetParameters.
// The properties defined here become UI controls in the Assistant application
// when configuring and running this extension.
//
// DEVELOPER GUIDE:
// 1. Add properties with appropriate attributes to create UI controls
// 2. Use attribute decorations to customize the appearance and behavior
// 3. Set default values where appropriate
//-----------------------------------------------------------------------------

namespace SetParameters;

public partial class SetParametersArgs
{
    internal class ParameterAutoFillCollector : IRevitAutoFillCollector<SetParametersArgs>
    {
        public Dictionary<string, string> Get(UIApplication uiApplication, SetParametersArgs args)
        {
            var uniqueResult = new Dictionary<string, string>();
            try
            {
                var result = new Dictionary<string, string>();
                var document = uiApplication.ActiveUIDocument?.Document;
                if (document is null) return result;

                var allParams = new FilteredElementCollector(document).OfClass(typeof(ParameterElement)).OfType<ParameterElement>().ToList();

                foreach (var param in allParams)
                {
                    var paramDef = param.GetDefinition();
                    var displayName = paramDef.Name;
#if R2025_OR_GREATER
                    var groupId = paramDef.GetGroupTypeId();
                    var groupName = LabelUtils.GetLabelForGroup(groupId);
#else
                    var groupName = "OTHERS";
                    var paramGroup = paramDef.ParameterGroup;
                    if (paramGroup != BuiltInParameterGroup.INVALID)
                       groupName = paramGroup.ToString().Substring(3);
#endif
                    displayName += " (" + groupName + ")";
                    result.Add(paramDef.Id.ToString(), displayName);
                }

                var seenValues = new HashSet<string>();

                foreach (var kvp in result)
                {
                    if (!seenValues.Contains(kvp.Value))
                    {
                        seenValues.Add(kvp.Value);
                        uniqueResult.Add(kvp.Key, kvp.Value);
                    }
                }
            }
            catch { }
            return uniqueResult;
        }
    }
}