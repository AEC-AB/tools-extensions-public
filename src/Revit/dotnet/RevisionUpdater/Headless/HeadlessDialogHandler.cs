namespace RevisionUpdater.Headless;

public class HeadlessDialogHandler
{
    private bool _isModless;

    public void SetModless()
    {
        _isModless = true;
    }

    public void RemoveModless()
    {
        _isModless = false;
    }

    public bool IsModless()
    {
        return _isModless;
    }
}