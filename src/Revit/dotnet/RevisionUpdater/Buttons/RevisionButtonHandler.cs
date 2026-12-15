using RevisionUpdater.Commands;
using RevisionUpdater.Statuses;

namespace RevisionUpdater.Buttons;

public class RevisionButtonHandler : IDisposable
{
    private readonly RevisionUpdaterContext _context;
    private readonly RevisionButtonWindowsHandler _revisionButtonWindowsHandler;

    private readonly string _buttonPrefix;
    private readonly string _statusButtonId;
    private readonly string _holdButtonId;
    private readonly string _unregisterButtonId;
    private readonly string _changesButtonId;
    private readonly List<string> _buttonIds = [];
    private readonly string _tabName = "Revision Updater";
    private readonly string _panelName = "Revisions";

    public RevisionButtonHandler(RevisionUpdaterContext context, RevisionButtonWindowsHandler revisionButtonWindowsHandler)
    {
        _context = context;
        _revisionButtonWindowsHandler = revisionButtonWindowsHandler;

        var buttonGuid = context.UpdaterSessionGuids.ButtonGuid;
        _buttonPrefix = "RevisionUpdaterButton_";
        var buttonId = _buttonPrefix + buttonGuid + "_";

        _unregisterButtonId = buttonId + "Unregister";
        _buttonIds.Add(_unregisterButtonId);

        _statusButtonId = buttonId + "Statuses";
        _buttonIds.Add(_statusButtonId);

        _holdButtonId = buttonId + "Hold";
        _buttonIds.Add(_holdButtonId);

        _changesButtonId = buttonId + "Revisions";
        _buttonIds.Add(_changesButtonId);
    }

    public void AddButtons()
    {
        ImageProvider.DarkMode = UIThemeManager.CurrentTheme == UITheme.Dark;

        var panel = GetOrCreatePanel();
        if (_context.IsDevelopment)
            AddUnregisterButton(panel);
        else
            HideButtonIfExists(_unregisterButtonId);

        AddChangesButtons(panel);
        AddStatusButtons(panel);
    }

    private void AddUnregisterButton(RibbonPanel panel)
    {
        if (SetButtonVisibleIfExists(_unregisterButtonId))
            return;

        panel.AddItem(UnregisterCommand.GetButtonData(_unregisterButtonId));
    }

    private void HideButtonIfExists(string buttonId)
    {
        var button = GetButton(buttonId);

        if (button is null)
            return;

        button.Visible = false;
    }

    private void AddChangesButtons(RibbonPanel panel)
    {
        if (SetButtonVisibleIfExists(_changesButtonId))
            return;

        ChangesCommandButtons.AddButtons(panel, _changesButtonId);
    }

    private bool SetButtonVisibleIfExists(string _buttonId)
    {
        var button = GetButton(_buttonId);
        if (button is null)
            return false;

        button.Visible = true;
        return true;
    }

    private void AddStatusButtons(RibbonPanel panel)
    {
        var statusButtons = GetButton(_statusButtonId) as PulldownButton;
        var holdButton = GetButton(_holdButtonId) as PulldownButton;

        if (statusButtons is null || holdButton is null)
        {
                var statusButtonData = new PulldownButtonData(_statusButtonId, "Set status")
                {
                    ToolTip = """
                        Use this button to set the status on elements.
                        """,
                    Image = ImageProvider.GetImageFromPngStream("flag_check_16")
                };

                var holdButtonData = new PulldownButtonData(_holdButtonId, "Set HOLD")
                {
                    ToolTip = """
                        Use this button to set the hold status on elements.

                        The hold status is appended to the current status.
                        """,
                    Image = ImageProvider.GetImageFromPngStream("back_hand_16")
                };

            var buttons = panel.AddStackedItems(statusButtonData, holdButtonData);

            statusButtons = buttons.First(x => x.Name == _statusButtonId) as PulldownButton;
            holdButton = buttons.First(x => x.Name == _holdButtonId) as PulldownButton;

            holdButton.AddPushButton(AddHoldCommand.GetButtonData(_holdButtonId + "_AddHold"));
            holdButton.AddPushButton(RemoveHoldCommand.GetButtonData(_holdButtonId + "_RemoveHold"));

        }
        else
        {
            statusButtons.Visible = true;
            holdButton.Visible = true;
        }

        var setStatuses = new SetStatuses(_context.RegisterRevisionUpdaterArgs.StatusParameterDefinition);

        foreach (var status in  _context.RegisterRevisionUpdaterArgs.Statuses)
        {
            var buttonId = _statusButtonId + "_Status_" + status.Value;
            setStatuses.AddStatus(buttonId, status);
        }

        _revisionButtonWindowsHandler.AddSubButtons(statusButtons!, setStatuses);
    }

    public void HideButtons()
    {
        var panel = GetPanel();

        if (panel is null)
            return;

        foreach (var buttonId in _buttonIds)
        {
            var button = GetButton(buttonId);
            if (button is null)
                continue;
            button.Visible = false;
        }

        if (panel.GetItems().Any(x => x.Visible))
            return;

        panel.Visible = false;
    }

    private RibbonItem? GetButton(string buttonId)
    {
        RibbonPanel? panel = GetPanel();

        if (panel is null)
            return null;

        return panel.GetItems().FirstOrDefault(x => x.Name == buttonId);
    }

    public RibbonPanel? GetPanel()
    {
        var uiApplication = _context.UIApplication;
        if (_revisionButtonWindowsHandler.GetTab(_tabName) is null)
            return null;
        var panels = uiApplication.GetRibbonPanels(_tabName);
        return panels.FirstOrDefault(x => x.Name == _panelName);
    }

    private RibbonPanel GetOrCreatePanel()
    {
        var uiApplication = _context.UIApplication;

        var panel = GetPanel();

        if (panel is not null)
        {
            panel.Visible = true;
            return panel;
        }

        try { uiApplication.CreateRibbonTab(_tabName); } catch (Autodesk.Revit.Exceptions.ArgumentException) { }
        return uiApplication.CreateRibbonPanel(_tabName, _panelName);
    }

    public void Dispose()
    {
        HideButtons();
    }
}