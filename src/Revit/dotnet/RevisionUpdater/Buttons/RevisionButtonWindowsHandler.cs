using Autodesk.Revit.UI;
using Autodesk.Windows;
using RevisionUpdater.Commands;
using RevisionUpdater.SelectionFilters;
using RevisionUpdater.Statuses;
using System.Reflection;
using System.Windows;
using System.Windows.Controls.Ribbon;
using System.Windows.Input;
using UIFramework;

namespace RevisionUpdater.Buttons;

public static class RibbonItemExtensions
{
    public static TRibbonItem GetRibbonItem<TRibbonItem>(this Autodesk.Revit.UI.RibbonItem button) where TRibbonItem : Autodesk.Windows.RibbonItem
    {
        var type = button.GetType();
        var getRibbonItemMethod = type.GetMethod("getRibbonItem", BindingFlags.NonPublic | BindingFlags.Instance) ??
            throw new NullReferenceException("Failed to get getRibbonItem method from RibbonItem");

        return getRibbonItemMethod.Invoke(button, null) as TRibbonItem ??
            throw new NullReferenceException("getRibbonItem method on RibbonItem returned null");
    }

    public static IDisposable SetCommandHandler<TRibbonItem>(this Autodesk.Revit.UI.RibbonItem button,
        IExternalEventHandler eventHandler,
        UIApplication uiApplication,
        Func<UIApplication, bool> canExecute) where TRibbonItem : Autodesk.Windows.RibbonButton
    {
        var ribbonItem = button.GetRibbonItem<TRibbonItem>();
        var externalEvent = ExternalEvent.Create(eventHandler);
        var command = new EventHandlerCommand(externalEvent, uiApplication, canExecute);
        ribbonItem.CommandHandler = command;
        return command;
    }

    public static void ClearItems(this PulldownButton splitButton)
    {
        var ribbonSplitButton = splitButton.GetRibbonItem<Autodesk.Windows.RibbonSplitButton>();
        ribbonSplitButton.Items.Clear();
        var m_ItemsNameDictionary = splitButton.GetType().GetField("m_ItemsNameDictionary", BindingFlags.NonPublic | BindingFlags.Instance) ??
            throw new NullReferenceException("Failed to get m_ItemsNameDictionary field from splitButton");

        var dictionary = m_ItemsNameDictionary.GetValue(splitButton) as Dictionary<string, PushButton> ??
            throw new NullReferenceException("Failed to get m_ItemsNameDictionary value from splitButton");

        dictionary.Clear();
    }
}

public class RevisionButtonWindowsHandler(RevisionUpdaterContext context) : IDisposable
{
    private readonly RevisionUpdaterContext _context = context;
    private readonly List<IDisposable> _commands = [];

    private void ClearCommands()
    {
        foreach (var command in _commands)
            command.Dispose();

        _commands.Clear();
    }

    public void AddSubButtons(PulldownButton splitbutton, SetStatuses setStatuses)
    {
        ClearCommands();
        splitbutton.ClearItems();

        foreach (var statusKey in setStatuses.GetAllKeys())
        {
            var status = setStatuses.GetStatus(statusKey) ??
                throw new InvalidOperationException("Status is null");

            var text = $"{status.Value} | {status.ToolTip}";

            var pushButtonData = new PushButtonData(statusKey, text, ShowElementDetailsCommand.AssemblyName, ShowElementDetailsCommand.ClassName)
            {
                ToolTip = status.ToolTip
            };

            var eventHandler = new SetParameterEventHandler(_context, status);

            var pushButton = splitbutton.AddPushButton(pushButtonData);
            var command = pushButton.SetCommandHandler<Autodesk.Windows.RibbonButton>(eventHandler, _context.UIApplication, uiApplication =>
            {
                var currentDocument = uiApplication.ActiveUIDocument?.Document;

                if (currentDocument is null)
                    return false;
                return currentDocument.GetHashCode() == _context.Document.GetHashCode();
            });

            _commands.Add(command);
        }
    }

    internal void RemoveButton(string tabName, string panelName, string statusButtonId)
    {
        var panel = RevitRibbonControl.RibbonControl.FindPanel($"CustomCtrl_%{tabName}%{panelName}", false);
        var item = RevitRibbonControl.RibbonControl.findRibbonItemById($"CustomCtrl_%CustomCtrl_%{tabName}%{panelName}%{statusButtonId}");

        if (item is not null)
            panel.Source.Items.Remove(item);

        if (panel.Source.Items.Any(x => x.IsVisible))
            return;

        if (IsCustom(panel) == false)
            return;

        panel.IsVisible = false;
    }

    private bool IsCustom(Autodesk.Windows.RibbonPanel panel)
    {
        return panel.Source.Id.StartsWith("CustomCtrl_");
    }

    internal Autodesk.Windows.RibbonTab GetTab(string tabName)
    {
        return RevitRibbonControl.RibbonControl.FindTab(tabName);
    }

    public void Dispose()
    {
        ClearCommands();
    }
}

internal class EventHandlerCommand(ExternalEvent eventHandler, UIApplication uiApplication, Func<UIApplication,bool> canExecute) : ICommand, IDisposable
{
    private readonly ExternalEvent _eventHandler = eventHandler;
    private readonly UIApplication _uiAppication = uiApplication;
    private readonly Func<UIApplication,bool> _canExecute = canExecute;
    private bool _isDisposed;

    public void Execute(object? parameter)
    {
        if (_isDisposed)
            return;

        _eventHandler.Raise();
    }
    public bool CanExecute(object? parameter)
    {
        if (_isDisposed)
            return false;

        return _canExecute(_uiAppication);
    }

    public event EventHandler? CanExecuteChanged;

    public void Dispose()
    {
        if (_isDisposed)
            return;

        _eventHandler.Dispose();
        _isDisposed = true;
    }
}

internal class SetParameterEventHandler(RevisionUpdaterContext context, SetStatus status) : IExternalEventHandler
{
    private readonly InternalDefinition _statusParameterDefinition = context.RegisterRevisionUpdaterArgs.StatusParameterDefinition;
    private readonly Document _document = context.Document;
    private readonly UIDocument _uiDocument = new(context.Document);
    private readonly SetStatus _status = status;

    public void Execute(UIApplication app)
    {
        var selectedElements = ParameterSelectionFilter.GetSelection(_uiDocument, _statusParameterDefinition);

        var transactionName = $"Set parameter {_statusParameterDefinition.Name} to {_status.Value}";
        using var transaction = new Transaction(_document, transactionName);
        transaction.Start();

        foreach (var elementId in selectedElements)
        {
            var element = _document.GetElement(elementId);
            if (element is null)
                continue;
            var parameter = element.get_Parameter(_statusParameterDefinition);
            if (parameter is null)
                continue;

            if (parameter.IsReadOnly)
                continue;

            parameter.Set(_status.Value);
        }

        transaction.Commit();
    }

    public string GetName()
    {
        return "SetParameterEventHandler";
    }
}