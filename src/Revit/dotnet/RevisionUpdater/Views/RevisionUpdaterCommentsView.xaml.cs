using System.Windows;

namespace RevisionUpdater.Views;

/// <summary>
/// Interaction logic for RevisionUpdaterCommentsView.xaml
/// </summary>
public partial class RevisionUpdaterCommentsView : Window
{
    public RevisionUpdaterCommentsView()
    {
        InitializeView();
        Closed += OnClosed;
    }

    private void InitializeView()
    {
        ViewXamlLoader.LoadComponent(this, "views/revisionupdatercommentsview.xaml");
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        Loaded -= Window_Loaded;
        Closed -= OnClosed;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (ReasonText is null)
            return;

        ReasonText.Focus();
        ReasonText.SelectAll();
    }
}