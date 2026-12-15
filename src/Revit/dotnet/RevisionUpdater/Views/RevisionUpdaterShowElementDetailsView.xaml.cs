using RevisionUpdater.ViewModels;
using System.Windows;

namespace RevisionUpdater.Views;

/// <summary>
/// Interaction logic for RevisionUpdaterShowElementDetailsView.xaml
/// </summary>
public partial class RevisionUpdaterShowElementDetailsView : Window, IDisposable
{
    private bool _isDisposing;

    public RevisionUpdaterShowElementDetailsView(RevisionUpdaterShowElementDetailsViewModel viewModel)
    {
        HandleClosingEvent();
        DataContext = viewModel;
        InitializeView();
    }

    private void InitializeView()
    {
        ViewXamlLoader.LoadComponent(this, "views/revisionupdatershowelementdetailsview.xaml");
    }

    private void HandleClosingEvent()
    {
        Closing += (sender, e) =>
        {
            if (_isDisposing)
                return;

            e.Cancel = true;
            Hide();
        };
    }

    public void ShowAndActivate()
    {
        if (IsVisible)
            return;

        Show();
        Activate();
    }

    public void Dispose()
    {
        _isDisposing = true;
        Close();
        _isDisposing = false;
        DataContext = null;
    }
}
