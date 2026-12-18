using RevisionUpdater.Services;

namespace RevisionUpdater.Updaters;

public class ClearValuesUpdater(
    SyncState syncState,
    RevisionUpdaterContext context
    ) : IUpdater, IDisposable
{
    private readonly RevisionUpdaterContext _context = context;
    private readonly SyncState _syncState = syncState;

    private IReadOnlyCollection<InternalDefinition>? _definitions;

    public void Register()
    {
        var args = _context.RegisterRevisionUpdaterArgs;
        var updaterId = GetUpdaterId();
        LogTrace($"ClearValuesUpdater.Register start. document='{_context.Document.Title}', updaterId='{updaterId}', isRegistered={UpdaterRegistry.IsUpdaterRegistered(updaterId, _context.Document)}");

        var definitions = new List<InternalDefinition>
        {
            args.DateParameterDefinition,
            args.ChangedDateParameterDefinition,
            args.CommentsParameterDefinition
        };

        try
        {
            _definitions = definitions;
            UpdaterRegistry.RegisterUpdater(this, _context.Document, true);
            LogTrace($"ClearValuesUpdater.Register registered updater. updaterId='{updaterId}', isRegistered={UpdaterRegistry.IsUpdaterRegistered(updaterId, _context.Document)}");
            UpdaterRegistry.AddTrigger(updaterId, _context.Document, args.ElementFilter, Element.GetChangeTypeElementAddition());
            LogTrace($"ClearValuesUpdater.Register complete. resetDefinitions={_definitions.Count}");
        }
        catch (Exception e)
        {
            LogError(e, $"ClearValuesUpdater.Register failed. document='{_context.Document.Title}', updaterId='{updaterId}', isRegistered={UpdaterRegistry.IsUpdaterRegistered(updaterId, _context.Document)}, resetDefinitions={definitions.Count}");
            throw;
        }
    }

    public void Execute(UpdaterData data)
    {
        try
        {
            LogTrace($"ClearValuesUpdater.Execute start. updaterId='{GetUpdaterId()}', disableExecution={_syncState.DisableExecution}");

            if (_definitions is null)
            {
                LogTrace("ClearValuesUpdater.Execute skipped because definitions are not initialized");
                return;
            }

            if (_syncState.DisableExecution)
            {
                LogTrace("ClearValuesUpdater.Execute skipped because sync state disabled execution");
                return;
            }

            var document = data.GetDocument();
            var elementIds = data.GetAddedElementIds();

            if (document is null || elementIds is null)
            {
                LogTrace("ClearValuesUpdater.Execute skipped because document or added element ids are null");
                return;
            }

            LogTrace($"ClearValuesUpdater.Execute processing added elements. count={elementIds.Count}, ids=[{string.Join(",", elementIds.Take(50).Select(id => id.ToLong()))}]");

            foreach (var item in elementIds)
            {
                if (item == ElementId.InvalidElementId) continue;

                using var element = document.GetElement(item);

                try
                {
                    if (element is null)
                        continue;

                    var isPartOfGroup = element.GroupId != ElementId.InvalidElementId;

                    SetParameter(element, _context.RegisterRevisionUpdaterArgs.StatusParameterDefinition, _context.RegisterRevisionUpdaterArgs.DefaultStatusValue, isPartOfGroup);

                    foreach (var definition in _definitions)
                        SetParameter(element, definition, null, isPartOfGroup);
                }
                catch
                {
                    // ignore
                }
            }

            LogTrace("ClearValuesUpdater.Execute complete");
        }
        catch (Exception e)
        {
            LogError(e, "ClearValuesUpdater execution failed");
            // Never throw from updater callbacks.
        }
    }

    private void SetParameter(Element element, InternalDefinition definition, string? resetValue, bool isPartOfGroup)
    {
        if (isPartOfGroup && !definition.VariesAcrossGroups)
            return;

        using var parameter = element.get_Parameter(definition);

        if (parameter is null)
            return;

        if (parameter.IsReadOnly)
            return;

        switch (parameter.StorageType)
        {
            case StorageType.Integer:
                parameter.Set(resetValue is null ? 0 : int.TryParse(resetValue, out var intValue) ? intValue : 0);
                break;
            case StorageType.Double:
                parameter.Set(resetValue is null ? 0.0 : double.TryParse(resetValue, out var doubleValue) ? doubleValue : 0.0);
                break;
            case StorageType.ElementId:
                parameter.Set(resetValue is null ?
                                ElementId.InvalidElementId :
                                long.TryParse(resetValue, out var elementId) ? elementId.ToElementId() : ElementId.InvalidElementId);
                break;
            case StorageType.String:
                parameter.Set(resetValue is null ? string.Empty : resetValue);
                break;
        }

    }

    public UpdaterId GetUpdaterId()
    {
        return new UpdaterId(new AddInId(_context.AddinId), _context.UpdaterSessionGuids.ClearValuesUpdaterGuid);
    }

    public ChangePriority GetChangePriority()
    {
        return ChangePriority.MEPFixtures;
    }

    public string GetUpdaterName()
    {
        return "Revisjon Updater Clear Parameter values";
    }

    public string GetAdditionalInformation()
    {
        return "Clears out revision parameter values when copying _elements";
    }

    public void Dispose()
    {
        // When the document has been closed Revit has already dropped its updaters, and
        // touching the closed document throws, which would abort disposing the whole scope.
        if (!_context.HasValidDocument)
            return;

        var clearValuesUpdater = GetUpdaterId();

        if (UpdaterRegistry.IsUpdaterRegistered(clearValuesUpdater, _context.Document))
            UpdaterRegistry.UnregisterUpdater(clearValuesUpdater, _context.Document);

        LogTrace($"ClearValuesUpdater.Dispose complete. updaterId='{clearValuesUpdater}'");
    }

    private static void LogTrace(string message)
    {
        try
        {
            RevisionUpdaterServices.GetService<ILog>().Trace(message);
        }
        catch
        {
            // Never throw from updater callbacks.
        }
    }

    private static void LogError(Exception exception, string message)
    {
        try
        {
            RevisionUpdaterServices.GetService<ILog>().Error(exception, message);
        }
        catch
        {
            // Never throw from updater callbacks.
        }
    }
}