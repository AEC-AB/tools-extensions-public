using RevisionUpdater.ParameterCache;

namespace RevisionUpdater.Collectors;

public class ParameterCollector : IRevitAutoFillCollector<RevisionUpdaterArgs>
{
    private Dictionary<string, string>? _result = null;

    public Dictionary<string, string> Get(UIApplication uiApplication, RevisionUpdaterArgs args)
    {
        if (_result != null)
            return _result;

        var result = new Dictionary<string, string>();
        try
        {
            if (uiApplication.ActiveUIDocument?.Document is not { } document)
                return result;

#if R2022_OR_GREATER
            var parameterReferences = document.GetParameterReferences().WhereCategoryIsModelCategory().OfParameterType(SpecTypeId.String.Text, SpecTypeId.Int.Integer);
#else
            var parameterReferences = document.GetParameterReferences().WhereCategoryIsModelCategory().OfParameterType(ParameterType.Text, ParameterType.Integer);
#endif

            foreach (var parameterReference in parameterReferences)
                result.Add(parameterReference.GetIdAndName(), parameterReference.GenereateTitle());
        }
        catch { }
        _result = result;
        return result;
    }
}