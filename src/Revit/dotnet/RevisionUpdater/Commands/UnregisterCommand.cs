using Autodesk.Revit.Attributes;
using RevisionUpdater.Services;

namespace RevisionUpdater.Commands;

[Transaction(TransactionMode.Manual)]
public class UnregisterCommand : IExternalCommand
{
    private static readonly Type _type = typeof(UnregisterCommand);
    private const string RevisionButtonPrefix = "RevisionUpdaterButton_";
    private const string RevisionTabName = "Revision Updater";
    private const string RevisionPanelName = "Revisions";
    private static readonly HashSet<string> _updaterNames =
    [
        "RevisionOnLockedElements",
        "SetLockedStatusUpdater",
        "Revisjon Updater Clear Parameter values"
    ];

    public static string AssemblyName => _type.Assembly.Location;
    public static string ClassName => _type.FullName;

    public static RibbonItemData GetButtonData(string buttonId)
    {
        var buttonData = new PushButtonData(buttonId, "Remove", AssemblyName, ClassName)
        {
            ToolTip = "Revision Updater"
        };

        return buttonData;
    }

    public Autodesk.Revit.UI.Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        LogTrace($"UnregisterCommand.Execute entry. {RevisionUpdaterServices.DescribeAssemblyContext(_type)}");

        if (CommandLoadContextBridge.TryRedirectExternalCommand(_type, commandData, ref message, elements, out var redirectedResult))
        {
            LogTrace($"UnregisterCommand.Execute redirected. {RevisionUpdaterServices.DescribeAssemblyContext(_type)}");
            return redirectedResult;
        }

        if (commandData.Application.ActiveUIDocument?.Document is not { } document)
        {
            message = "No Revit model is open";
            return Autodesk.Revit.UI.Result.Failed;
        }

        LogTrace($"UnregisterCommand.Execute start. document='{document.Title}', documentKey='{document.GetHashCode()}', path='{document.PathName}', {RevisionUpdaterServices.DescribeAssemblyContext(_type)}");

        RevisionUpdaterServices.UnRegister(document);
        LogTrace("UnregisterCommand.Execute completed services unregister");

        ForceUnregisterLegacyUpdaters(document);
        LogTrace("UnregisterCommand.Execute completed legacy updater unregister");

        HideRevisionUpdaterButtons(commandData.Application);
        LogTrace("UnregisterCommand.Execute completed ribbon cleanup");

        return Autodesk.Revit.UI.Result.Succeeded;
    }

    private static void ForceUnregisterLegacyUpdaters(Document document)
    {
        try
        {
            var updaterInfos = UpdaterRegistry.GetRegisteredUpdaterInfos(document).ToList();
            var matchingUpdaters = 0;
            var unregisteredUpdaters = 0;

            LogTrace($"ForceUnregisterLegacyUpdaters start. document='{document.Title}', documentKey='{document.GetHashCode()}', registeredUpdaterInfos={updaterInfos.Count}");

            foreach (var updaterInfo in updaterInfos)
            {
                var updaterName = GetUpdaterName(updaterInfo);

                if (string.IsNullOrEmpty(updaterName) || !_updaterNames.Contains(updaterName))
                    continue;

                matchingUpdaters++;

                if (GetUpdaterId(updaterInfo) is not { } updaterId)
                {
                    LogTrace($"ForceUnregisterLegacyUpdaters skipped matching updater because updater id could not be resolved. updaterName='{updaterName}'");
                    continue;
                }

                var isRegistered = UpdaterRegistry.IsUpdaterRegistered(updaterId, document);
                LogTrace($"ForceUnregisterLegacyUpdaters inspected updater. updaterName='{updaterName}', updaterId='{updaterId}', isRegistered={isRegistered}");

                if (isRegistered)
                {
                    UpdaterRegistry.UnregisterUpdater(updaterId, document);
                    unregisteredUpdaters++;
                    LogTrace($"ForceUnregisterLegacyUpdaters unregistered updater. updaterName='{updaterName}', updaterId='{updaterId}'");
                }
            }

            LogTrace($"ForceUnregisterLegacyUpdaters complete. document='{document.Title}', matchingUpdaters={matchingUpdaters}, unregisteredUpdaters={unregisteredUpdaters}");
        }
        catch (Exception e)
        {
            LogWarn(e, $"Failed to force unregister legacy updaters. document='{document.Title}', documentKey='{document.GetHashCode()}', path='{document.PathName}'");
        }
    }

    private static void HideRevisionUpdaterButtons(UIApplication application)
    {
        try
        {
            LogTrace($"HideRevisionUpdaterButtons start. tab='{RevisionTabName}', panel='{RevisionPanelName}'");

            var panel = application
                .GetRibbonPanels(RevisionTabName)
                .FirstOrDefault(x => x.Name == RevisionPanelName);

            if (panel is null)
            {
                LogTrace($"HideRevisionUpdaterButtons skipped because panel was not found. tab='{RevisionTabName}', panel='{RevisionPanelName}'");
                return;
            }

            var hiddenButtons = 0;

            foreach (var item in panel.GetItems())
            {
                if (!item.Name.StartsWith(RevisionButtonPrefix, StringComparison.Ordinal))
                    continue;

                item.Visible = false;
                hiddenButtons++;
            }

            if (!panel.GetItems().Any(x => x.Visible))
                panel.Visible = false;

            LogTrace($"HideRevisionUpdaterButtons complete. hiddenButtons={hiddenButtons}, panelVisible={panel.Visible}");
        }
        catch (Exception e)
        {
            LogWarn(e, $"HideRevisionUpdaterButtons failed. tab='{RevisionTabName}', panel='{RevisionPanelName}'");
        }
    }

    private static void LogTrace(string message)
    {
        try
        {
            NLog.LogManager.GetCurrentClassLogger().Trace(message);
        }
        catch
        {
            // Ignore logging failures during best-effort cleanup.
        }
    }

    private static void LogWarn(Exception exception, string message)
    {
        try
        {
            NLog.LogManager.GetCurrentClassLogger().Warn(exception, message);
        }
        catch
        {
            // Ignore logging failures during best-effort cleanup.
        }
    }

    private static string? GetUpdaterName(object updaterInfo)
    {
        var type = updaterInfo.GetType();

        var property = type.GetProperty("UpdaterName");
        if (property?.GetValue(updaterInfo) is string updaterName)
            return updaterName;

        var method = type.GetMethod("GetUpdaterName", Type.EmptyTypes);
        if (method?.Invoke(updaterInfo, null) is string updaterNameFromMethod)
            return updaterNameFromMethod;

        return null;
    }

    private static UpdaterId? GetUpdaterId(object updaterInfo)
    {
        var type = updaterInfo.GetType();

        var property = type.GetProperty("UpdaterId");
        if (property?.GetValue(updaterInfo) is UpdaterId updaterId)
            return updaterId;

        var method = type.GetMethod("GetUpdaterId", Type.EmptyTypes);
        if (method?.Invoke(updaterInfo, null) is UpdaterId updaterIdFromMethod)
            return updaterIdFromMethod;

        return null;
    }
}