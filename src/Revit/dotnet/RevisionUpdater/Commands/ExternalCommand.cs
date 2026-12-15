using RevisionUpdater.Services;

namespace RevisionUpdater.Commands;

public abstract class ExternalCommand<TSelf> : IExternalCommand
{
    private static readonly Type _type = typeof(TSelf);
    public static string AssemblyName => _type.Assembly.Location;
    public static string ClassName => _type.FullName;

    public static void AddAvailability<TAvailability>(PushButtonData buttonData) where TAvailability : IExternalCommandAvailability
    {
        buttonData.AvailabilityClassName = typeof(TAvailability).FullName;
    }

    protected static void LogTrace(string message)
    {
        try
        {
            NLog.LogManager.GetCurrentClassLogger().Trace(message);
        }
        catch
        {
            // Ignore logging failures in external command diagnostics.
        }
    }

    public abstract Autodesk.Revit.UI.Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements);
}

public abstract class DocumentExternalCommand<TSelf> : ExternalCommand<TSelf>
{
    public static void AddAvailability(PushButtonData buttonData)
    {
        AddAvailability<DocumentExternalCommandAvailability>(buttonData);
    }

    public override Autodesk.Revit.UI.Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        LogTrace($"DocumentExternalCommand.Execute start. commandType='{typeof(TSelf).FullName}', {RevisionUpdaterServices.DescribeAssemblyContext(typeof(TSelf))}");

        if (CommandLoadContextBridge.TryRedirectExternalCommand(typeof(TSelf), commandData, ref message, elements, out var redirectedResult))
        {
            LogTrace($"DocumentExternalCommand.Execute redirected. commandType='{typeof(TSelf).FullName}', {RevisionUpdaterServices.DescribeAssemblyContext(typeof(TSelf))}");
            return redirectedResult;
        }

        if (commandData.Application.ActiveUIDocument?.Document is not Document document)
        {
            message = "No Revit model is open";
            return Autodesk.Revit.UI.Result.Failed;
        }

        LogTrace($"DocumentExternalCommand.Execute continuing in current context. commandType='{typeof(TSelf).FullName}', document='{document.Title}', documentKey='{document.GetHashCode()}'");
        return Execute(document, ref message, elements);
    }

    public abstract Autodesk.Revit.UI.Result Execute(Document document, ref string message, ElementSet elements);
}

public class DocumentExternalCommandAvailability : IExternalCommandAvailability
{
    private static void LogTrace(string message)
    {
        try
        {
            NLog.LogManager.GetCurrentClassLogger().Trace(message);
        }
        catch
        {
            // Ignore logging failures in command availability diagnostics.
        }
    }

    public bool IsCommandAvailable(UIApplication applicationData,
        CategorySet selectedCategories)
    {
        LogTrace($"DocumentExternalCommandAvailability.IsCommandAvailable start. {RevisionUpdaterServices.DescribeAssemblyContext(typeof(DocumentExternalCommandAvailability))}");

        if (CommandLoadContextBridge.TryRedirectAvailability(typeof(DocumentExternalCommandAvailability), applicationData, selectedCategories, out var redirectedResult))
        {
            LogTrace($"DocumentExternalCommandAvailability.IsCommandAvailable redirected. result={redirectedResult}. {RevisionUpdaterServices.DescribeAssemblyContext(typeof(DocumentExternalCommandAvailability))}");
            return redirectedResult;
        }

        if (applicationData.ActiveUIDocument?.Document is not { } document)
            return false;

        try
        {
            if (!RevisionUpdaterServices.TryGetService<RevisionUpdaterContext>(document, out var context))
                return false;

            if (context is null)
                return false;

            LogTrace($"DocumentExternalCommandAvailability.IsCommandAvailable continuing in current context. document='{document.Title}', documentKey='{document.GetHashCode()}', contextInitialized={context.IsInitialized}. {RevisionUpdaterServices.DescribeAssemblyContext(typeof(DocumentExternalCommandAvailability))}");
            return context.IsInitialized;
        }
        catch
        {
            return false;
        }
    }
}