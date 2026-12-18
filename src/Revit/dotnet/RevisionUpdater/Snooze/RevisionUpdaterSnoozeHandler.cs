namespace RevisionUpdater.Snooze;

public class RevisionUpdaterSnoozeHandler(
    RevisionUpdaterContext context
    ) : IDisposable
{
    private readonly SnoozeSessionStorage _snoozeSession = new(context.Document);
    private Timer? _timer = null;
    private bool _isDisposed;

    public void Snooze(IEnumerable<string> elementUniqueIds, Action onSnoozeElapsed)
    {
        ThrowIfDisposed();
        AddElements(elementUniqueIds);
        StartSnoozeTimer(onSnoozeElapsed);
    }

    public void AddElements(IEnumerable<string> elementUniqueIds)
    {
        ThrowIfDisposed();
        _snoozeSession.AddElements(elementUniqueIds);
    }

    public void StopSnoozeTimer()
    {
        ThrowIfDisposed();
        _timer?.Change(TimeSpan.FromMilliseconds(0), TimeSpan.FromMilliseconds(-1));
    }

    private void StartSnoozeTimer(Action onSnoozeElapsed)
    {
        ThrowIfDisposed();

        if (_timer is not null)
            _timer.Dispose();

        _timer = new Timer(state =>
        {
            onSnoozeElapsed();
            _timer?.Dispose();
        }, null, TimeSpan.FromMinutes(5), TimeSpan.FromMilliseconds(-1));
    }

    public IReadOnlyCollection<string>? GetSnoozeElements()
    {
        ThrowIfDisposed();
        return _snoozeSession.GetElements();
    }

    public bool HasSnoozeElements()
    {
        return GetSnoozeElements() is { Count: > 0 };
    }

    public void ClearSnoozeElements()
    {
        ThrowIfDisposed();

        var snoozeState = _snoozeSession.Get();

        if (snoozeState is null)
            return;

        snoozeState.ElementUniqueIds.Clear();
        _snoozeSession.Save(snoozeState);
    }

    public void Dispose()
    {
        if (_isDisposed)
            return;

        _timer?.Dispose();
        _timer = null;
        _snoozeSession.Dispose();
        _isDisposed = true;
    }

    private void ThrowIfDisposed()
    {
        if (_isDisposed)
            throw new ObjectDisposedException(nameof(RevisionUpdaterSnoozeHandler));
    }
}