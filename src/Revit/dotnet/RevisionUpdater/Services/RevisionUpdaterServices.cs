using Autodesk.Revit.DB.Events;
using LightInject;
using System.Reflection;
#if NET8_0_OR_GREATER
using System.Runtime.Loader;
#endif

namespace RevisionUpdater.Services;

public static class RevisionUpdaterServices
{
    private readonly static ServiceContainer _services = new();
    private readonly static Dictionary<string, Scope> _scopes = [];
    private readonly static HashSet<string> _registeredDocuments = [];
    private static int? _closingDocumentId;
    private static string? _closingDocumentKey;
    private static bool _assemblyResolverRegistered;
    private static bool _servicesRegistered;

    public static void Register()
    {
        LogInformation($"Services.Register invoked. {DescribeState()}");
        EnsureRegistered();
    }

    public static T GetService<T>()
    {
        EnsureRegistered();
        return _services.GetInstance<T>();
    }

    public static T GetService<T>(Document document)
    {
        EnsureRegistered();
        return GetOrCreateScope(document).GetInstance<T>();
    }

    public static bool TryGetService<T>(Document document, out T? service) where T : class
    {
        EnsureRegistered();

        var documentId = GetDocumentId(document);

        if (!_scopes.TryGetValue(documentId, out var scope))
        {
            LogInformation($"Services.TryGetService<{typeof(T).Name}> miss. scope not found for document key: {documentId}");
            service = null;
            return false;
        }

        service = scope.GetInstance<T>();
        LogInformation($"Services.TryGetService<{typeof(T).Name}> hit for document key: {documentId}");
        return true;
    }

    public static string DescribeAssemblyContext(Type type)
    {
        return DescribeAssemblyContext(type.Assembly);
    }

    public static string DescribeAssemblyContext(Assembly assembly)
    {
#if NET8_0_OR_GREATER
        var loadContext = AssemblyLoadContext.GetLoadContext(assembly);
        var loadContextName = loadContext?.Name ?? "<null>";
        var isDefaultLoadContext = ReferenceEquals(loadContext, AssemblyLoadContext.Default);
#else
        const string loadContextName = "<unsupported>";
        const bool isDefaultLoadContext = false;
#endif

        var moduleVersionId = assembly.ManifestModule.ModuleVersionId;

        return $"assembly='{assembly.FullName}', location='{assembly.Location}', mvid='{moduleVersionId}', loadContext='{loadContextName}', isDefaultLoadContext={isDefaultLoadContext}";
    }

    private static void EnsureRegistered()
    {
        if (_servicesRegistered)
            return;

        _services.RegisterFrom<CompositionRoot>();
        _services.AddLogging();
        RegisterAssemblyResolver();
        _servicesRegistered = true;
        LogInformation("Services.EnsureRegistered completed root registration");
    }

    /// <summary>
    /// Registers minimal assembly-resolution hooks needed by Revit runtime paths without
    /// proactively bridging RevisionUpdater into the default AssemblyLoadContext, which can
    /// create assembly-identity mismatches for WPF resource loading.
    /// </summary>
    private static void RegisterAssemblyResolver()
    {
        if (_assemblyResolverRegistered)
            return;

        var assembly = typeof(RevisionUpdaterServices).Assembly;
        var assemblyName = assembly.GetName().Name;

        AppDomain.CurrentDomain.AssemblyResolve += (_, args) =>
        {
            if (string.Equals(new System.Reflection.AssemblyName(args.Name).Name, assemblyName, StringComparison.OrdinalIgnoreCase))
            {
                TraceResolver($"Services.RegisterAssemblyResolver AppDomain hit. requested='{args.Name}'");
                return assembly;
            }

            return null;
        };

        _assemblyResolverRegistered = true;
        TraceResolver($"Services.RegisterAssemblyResolver registered bridge for '{assemblyName}'");
    }

    private static void TraceResolver(string message)
    {
        try
        {
            NLog.LogManager.GetCurrentClassLogger().Trace(message);
        }
        catch
        {
            // Avoid throwing from resolution callbacks.
        }
    }

    private static Scope GetOrCreateScope(Document document)
    {
        var documentId = GetDocumentId(document);

        if (!_scopes.TryGetValue(documentId, out var scope))
        {
            LogInformation("Registering services for document key: " + documentId + ". " + DescribeState());
            Register(document);
            scope = _services.BeginScope();
            _scopes.Add(documentId, scope);
            LogInformation("Scope created for document key: " + documentId + ". " + DescribeState());
        }
        else
        {
            LogInformation("Reusing scope for document key: " + documentId + ". " + DescribeState());
        }

        return scope;
    }

    private static void RemoveServices(string documentId)
    {
        LogInformation("RemoveServices invoked for document key: " + documentId + ". " + DescribeState());

        if (!_scopes.ContainsKey(documentId))
        {
            LogInformation("RemoveServices skipped; scope not found for document key: " + documentId + ". " + DescribeState());
            return;
        }

        var scope = _scopes[documentId];

        // Remove the scope before disposing it. If a service throws while disposing, the
        // half-disposed scope must not be reused by the next Register for this document,
        // or its still-initialized handlers throw "already initialized".
        _scopes.Remove(documentId);

        LogInformation("Disposing scope for document key: " + documentId + ". " + DescribeState());
        try
        {
            scope.Dispose();
            LogInformation("Disposed scope for document key: " + documentId + ". " + DescribeState());
        }
        catch (Exception e)
        {
            LogError(e, "Disposing scope failed for document key: " + documentId + ". " + DescribeState());
        }

        LogInformation("Services removed for document key: " + documentId + ". " + DescribeState());
    }

    public static void Register(Document document)
    {
        var documentId = GetDocumentId(document);

        if (_registeredDocuments.Contains(documentId))
        {
            LogInformation("Register(document) skipped; already registered for document key: " + documentId + ". " + DescribeState());
            return;
        }

        document.DocumentClosing += OnDocumentClosing;
        document.Application.DocumentClosed += OnDocumentClosed;
        AddRegisteredDocument(documentId, "Register(document)");
        LogInformation("Register(document) subscribed events for document key: " + documentId + ". " + DescribeState());
    }

    private static void OnDocumentClosed(object sender, DocumentClosedEventArgs e)
    {
        if (_closingDocumentId != e.DocumentId)
        {
            LogInformation($"DocumentClosed ignored. ExpectedId={_closingDocumentId}, ReceivedId={e.DocumentId}. {DescribeState()}");
            return;
        }

        if (_closingDocumentKey is not { } documentId)
            throw new InvalidOperationException("Closing document key is not set");

        LogInformation("Document closed event received for document key: " + documentId + $". closingDocumentId={_closingDocumentId}, receivedDocumentId={e.DocumentId}. " + DescribeState());

        RemoveServices(documentId);
        RemoveRegisteredDocument(documentId, "OnDocumentClosed");
        LogInformation("Document closed cleanup complete for document key: " + documentId + ". " + DescribeState());
    }

    private static void OnDocumentClosing(object sender, DocumentClosingEventArgs e)
    {
        _closingDocumentId = e.DocumentId;
        _closingDocumentKey = GetDocumentId(e.Document);
        LogInformation("Document closing event received for document key: " + _closingDocumentKey + $". closingDocumentId={_closingDocumentId}. " + DescribeState());
    }

    private static string GetDocumentId(Document document)
    {
        return document.GetHashCode().ToString();
    }

    public static void UnRegister(Document document)
    {
        var documentId = GetDocumentId(document);
        LogInformation("UnRegister invoked for document key: " + documentId + ". " + DescribeState());

        if (_registeredDocuments.Contains(documentId))
        {
            document.DocumentClosing -= OnDocumentClosing;
            document.Application.DocumentClosed -= OnDocumentClosed;
            RemoveRegisteredDocument(documentId, "UnRegister");
            LogInformation("UnRegister removed document event subscriptions for document key: " + documentId + ". " + DescribeState());
        }
        else
        {
            LogInformation("UnRegister did not find document in registered documents for document key: " + documentId + ". " + DescribeState());
        }

        RemoveServices(documentId);
        LogInformation("UnRegister complete for document key: " + documentId + ". " + DescribeState());
    }

    private static void AddRegisteredDocument(string documentId, string source)
    {
        LogInformation($"Adding document key to _registeredDocuments. source={source}, documentKey={documentId}. {DescribeState()}");
        _registeredDocuments.Add(documentId);
        LogInformation($"Added document key to _registeredDocuments. source={source}, documentKey={documentId}. {DescribeState()}");
    }

    private static void RemoveRegisteredDocument(string documentId, string source)
    {
        LogInformation($"Removing document key from _registeredDocuments. source={source}, documentKey={documentId}. {DescribeState()}");
        var removed = _registeredDocuments.Remove(documentId);
        LogInformation($"Removed document key from _registeredDocuments. source={source}, documentKey={documentId}, removed={removed}. {DescribeState()}");
    }

    private static string DescribeState()
    {
        return $"servicesRegistered={_servicesRegistered}, scopes={_scopes.Count}[{string.Join(",", _scopes.Keys)}], registeredDocuments={_registeredDocuments.Count}[{string.Join(",", _registeredDocuments)}], closingDocumentId={_closingDocumentId}, closingDocumentKey={_closingDocumentKey ?? "<null>"}";
    }

    private static void LogError(Exception exception, string message)
    {
        try
        {
            GetService<ILog>().Error(exception, message);
        }
        catch
        {
            // Avoid throwing from logging paths in Revit availability/runtime edge cases.
        }
    }

    private static void LogInformation(string message)
    {
        try
        {
            GetService<ILog>().Trace(message);
        }
        catch
        {
            // Avoid throwing from logging paths in Revit availability/runtime edge cases.
        }
    }
}