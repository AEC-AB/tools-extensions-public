using RevisionUpdater.Session;

namespace RevisionUpdater;

public class RevisionUpdaterContext() : IDisposable
{
    private Document? _document;
    private UIApplication? _uiApplication;
    private UpdaterSessionGuids? _updaterSessionGuids;
    private UpdaterSessionGuidHandler? _updaterSessionGuidHandler;
    private RegisterRevisionUpdaterArgs? _registerRevisionUpdaterArgs;

    public Guid AddinId { get; private set; }
    public bool IsDevelopment { get; private set; }
    public bool IsInitialized { get; private set; }
    public Document Document { get => _document ?? throw new InvalidOperationException("Document is not initialized"); }

    /// <summary>
    /// False once the document has been closed (or the context disposed). Revit throws
    /// InvalidObjectException for any API call on a closed document.
    /// </summary>
    public bool HasValidDocument => _document is { IsValidObject: true };
    public UIApplication UIApplication { get => _uiApplication ?? throw new InvalidOperationException("UIApplication is not initialized"); }
    public UpdaterSessionGuids UpdaterSessionGuids { get => _updaterSessionGuids ?? throw new InvalidOperationException("UpdaterSessionGuids is not initialized"); }
    public RegisterRevisionUpdaterArgs RegisterRevisionUpdaterArgs { get => _registerRevisionUpdaterArgs ?? throw new InvalidOperationException("RegisterRevisionUpdaterArgs is not initialized"); }

    public void Initialize(IRevitExtensionContext context)
    {
        _uiApplication = context.UIApplication;
        _document = _uiApplication.ActiveUIDocument?.Document ?? throw new NullReferenceException("No Revit model is open, when trying to initialize RevisionUpdaterContext");

        _updaterSessionGuidHandler = new UpdaterSessionGuidHandler(_document);
        _updaterSessionGuids = _updaterSessionGuidHandler.GetOrCreate();

    #if DEVELOPMENT_BUILD
        IsDevelopment = true;
    #else
        IsDevelopment = context.GetVariableValue("Development") == "true";
    #endif
        AddinId = context.UIApplication.Application.ActiveAddInId.GetGUID();
        IsInitialized = true;
    }

    public void CreateRevisionUpdaterArgs(RevisionUpdaterArgs args)
    {
        _registerRevisionUpdaterArgs = RegisterRevisionUpdaterArgs.Create(args, this);
    }

    public void Dispose()
    {
        _updaterSessionGuidHandler?.Dispose();
        _updaterSessionGuidHandler = null;
        _document = null;
        _uiApplication = null;
        _updaterSessionGuids = null;
        _registerRevisionUpdaterArgs = null;
        IsDevelopment = false;
        IsInitialized = false;
    }
}