using Autodesk.Revit.DB.Events;
using Newtonsoft.Json;
using System.Diagnostics;
using System.IO;

namespace RevisionUpdater.Storage;

public abstract class RevitSessionStorageBase<T> : IDisposable
{
    private readonly Document _document;
    // Kept separately: Document.Application throws once the document is closed.
    private readonly Autodesk.Revit.ApplicationServices.Application _application;
    protected readonly string _documentSessionRootPath;
    protected readonly string fileName;
    protected readonly string _sessionFilePath;

    private int? _closingDocumentId;

    protected RevitSessionStorageBase(Document document)
    {
        _document = document;
        _application = document.Application;
        fileName = typeof(T).Name + ".json";
        _documentSessionRootPath = GetSessionRootPath(document);
        _sessionFilePath = Path.Combine(_documentSessionRootPath, fileName);
    }

    public T Create()
    {
        var updaterSessionGuids = CreateDefaultInstance();
        Save(updaterSessionGuids);
        return updaterSessionGuids;
    }

    protected abstract T CreateDefaultInstance();

    public T? Get()
    {
        if (!File.Exists(_sessionFilePath))
            return default;

        var jsonContent = File.ReadAllText(_sessionFilePath);
        var data = JsonConvert.DeserializeObject<T>(jsonContent);

        return data;
    }

    public T GetOrCreate() => Get() ?? Create();

    public void Save(T sessionData)
    {
        SubscribeEventsIfFolderDontExsists();

        var jsonContent = JsonConvert.SerializeObject(sessionData);
        File.WriteAllText(_sessionFilePath, jsonContent);
    }

    public void Delete()
    {
        if (File.Exists(_sessionFilePath))
            File.Delete(_sessionFilePath);
    }

    private void SubscribeEventsIfFolderDontExsists()
    {
        if (Directory.Exists(_documentSessionRootPath))
            return;

        _document.DocumentClosing += Document_DocumentClosing;
        _application.DocumentClosed += Document_DocumentClosed;

        Directory.CreateDirectory(_documentSessionRootPath);
    }

    private static string GetSessionRootPath(Document document)
    {
        var processId = Process.GetCurrentProcess().Id;
        var documentHash = document.GetHashCode().ToString();
        var tempPath = Path.GetTempPath();
        var sessionRootPath = Path.Combine(tempPath, "Revit", "Sessions", processId.ToString(), documentHash);
        return sessionRootPath;
    }

    private void Document_DocumentClosing(object? sender, DocumentClosingEventArgs e)
    {
        _closingDocumentId = e.DocumentId;
    }

    private void Document_DocumentClosed(object? sender, DocumentClosedEventArgs e)
    {
        if (_closingDocumentId is not { } documentId)
            return;

        if (e.DocumentId != documentId)
            return;

        DeleteSession();
    }

    private void DeleteSession()
    {
        try
        {
            if (Directory.Exists(_documentSessionRootPath))
                Directory.Delete(_documentSessionRootPath, true);

            var parentPath = Path.GetDirectoryName(_documentSessionRootPath);

            if (!string.IsNullOrEmpty(parentPath) &&
                Directory.Exists(parentPath) &&
                Directory.GetDirectories(parentPath).Length == 0)
            {
                Directory.Delete(parentPath, true);
            }
        }
        catch { }
    }

    public void Dispose()
    {
        // Disposed from the DocumentClosed handler too, when the document is already
        // closed; touching its events then throws and would abort disposing the scope.
        if (_document.IsValidObject)
            _document.DocumentClosing -= Document_DocumentClosing;

        _application.DocumentClosed -= Document_DocumentClosed;
        DeleteSession();
    }
}