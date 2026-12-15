using RevisionUpdater.ParameterCache;

namespace RevisionUpdater.Collectors;

public class MultilineParameterCollector : IRevitAutoFillCollector<RevisionUpdaterArgs>
{
    public Dictionary<string, string> Get(UIApplication uiApplication, RevisionUpdaterArgs args)
    {
        var result = new Dictionary<string, string>();
        try
        {
            var document = uiApplication.ActiveUIDocument?.Document;
            if (document is null)
                return result;

#if R2022_OR_GREATER
            var parameterReferences = document.GetParameterReferences().WhereCategoryIsModelCategory().OfParameterType(SpecTypeId.String.MultilineText);
#else
            var parameterReferences = document.GetParameterReferences().WhereCategoryIsModelCategory().OfParameterType(ParameterType.MultilineText);
#endif

            foreach (var parameter in parameterReferences)
                result.Add(parameter.GetIdAndName(), parameter.GenereateTitle());
        }
        catch { }
        return result;
    }
}