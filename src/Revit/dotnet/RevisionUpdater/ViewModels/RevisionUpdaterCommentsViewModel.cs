using RevisionUpdater.Storage;
using System.Diagnostics;
using System.Windows.Threading;

namespace RevisionUpdater.ViewModels;

public class RevisionUpdaterCommentsViewModel : ValidationViewModelBase, IDisposable, IClosableViewModel, IResultViewModel<RevisionUpdaterCommentsViewResult>
{
    private bool _autoClose;
    private Action? _showElementDetilas;
    private Stopwatch? _stopWatch;
    private DispatcherTimer? _countDownTimer;

    public bool IsSnoozeRequested { get; private set; }

    private bool _requestedFromButtons;

    public RevisionUpdaterCommentsViewModel(RevisionUpdaterCommentsViewArgs args)
    {
        _showElementDetilas = args.ShowElementsDetails;

        Message = args.Message;
        RequireUserInput = args.ComparePreviews.Any(x => x.IsRequired);
        Comment = args.Comment;
        HelpUrl = args.HelpUrl;

        RequiredItemsCount = args.ComparePreviews.Count(x => x.IsRequired);
        HasRequiredItems = RequiredItemsCount > 0;

        OptionalItemsCount = args.ComparePreviews.Count(x => !x.IsRequired);
        HasOptionalItems = OptionalItemsCount > 0;

        CreateAutoCloseTimer(args.AutoCloseTimeSpan);
    }

    #region Properties
    public string? CountDown
    {
        get => Get<string?>();
        set => Set(value);
    }

    public string? Message
    {
        get => Get<string?>();
        set => Set(value);
    }

    public string? Comment
    {
        get => Get<string?>();
        set => When(value)
            .Validate(IsCommentValid, "Comment are required!")
            .Notify(OkCommand)
            .Set();
    }

    private bool IsCommentValid(string? value)
    {
        if (!RequireUserInput)
            return true;

        return !string.IsNullOrWhiteSpace(value);
    }

    public bool RequireUserInput
    {
        get => Get(false);
        set => Set(value);
    }

    public string? HelpUrl
    {
        get => Get<string?>();
        set => Set(value);
    }

    public int RequiredItemsCount { get; }
    public int OptionalItemsCount { get; }
    public bool HasRequiredItems { get; }
    public bool HasOptionalItems { get; }
    #endregion

    #region Commands

    public Command SnoozeCommand => Do(() => RequestClose(requestSnooze: true));

    public Command OkCommand => Do(() => RequestClose(requestSnooze: false)).IfValid(nameof(Comment));

    private void RequestClose(bool requestSnooze)
    {
        if (RequestCloseView is null)
            throw new InvalidOperationException("CloseAction is null");

        IsSnoozeRequested = requestSnooze;
        _requestedFromButtons = true;

        RequestCloseView();
    }

    public Command NagigateToHelpCommand => Do(NavigateToHelp);
    private void NavigateToHelp()
    {
        if (string.IsNullOrEmpty(HelpUrl))
            return;

        try
        {
            Process.Start(new ProcessStartInfo(HelpUrl) { UseShellExecute = true });
        }
        catch
        {
            // ignore
        }
    }

    public Command ShowElementDetilasCommand => Do(() => _showElementDetilas?.Invoke());

    #endregion

    public Action? RequestCloseView { get; set; }

    public RevisionUpdaterCommentsViewResult GetResult()
    {
        return new RevisionUpdaterCommentsViewResult
        {
            IsSnoozeRequested = IsSnoozeRequested,
            Comment = Comment,
            AutoClosed = _autoClose
        };
    }

    #region Private Methods
    private void CreateAutoCloseTimer(TimeSpan autoCloseTimeSpan)
    {
        if (autoCloseTimeSpan == TimeSpan.Zero)
            return;

        _stopWatch = Stopwatch.StartNew();

        _countDownTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };

        _countDownTimer.Tick += (s, e) =>
        {
            var elapsed = _stopWatch.Elapsed;
            var remaining = autoCloseTimeSpan - elapsed;
            if (remaining <= TimeSpan.Zero)
            {
                if (RequestCloseView is null)
                    throw new InvalidOperationException("CloseAction is null");

                _autoClose = true;
                RequestCloseView();
                return;
            }

            CountDown = remaining.ToReadableString();
        };

        _stopWatch.Restart();
        _countDownTimer.Start();

        CountDown = autoCloseTimeSpan.ToString();
    }

    #endregion

    protected override void DisposeInternal()
    {
        _showElementDetilas = null;
        RequestCloseView = null;
        _stopWatch?.Stop();
        _stopWatch = null;
        _countDownTimer?.Stop();
        _countDownTimer = null;
        base.DisposeInternal();
    }

    public bool CanCloseView()
    {
        if (_requestedFromButtons == false)
            return true;

        _requestedFromButtons = false;

        if (IsSnoozeRequested)
            return true;

        if (RequireUserInput && HasErrors)
            return false;

        return true;
    }
}