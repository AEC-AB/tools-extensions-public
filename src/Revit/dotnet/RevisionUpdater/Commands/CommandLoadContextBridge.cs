using System.Reflection;
using RevisionUpdater.Services;
#if NET8_0_OR_GREATER
using System.Runtime.Loader;
#endif

namespace RevisionUpdater.Commands;

internal static class CommandLoadContextBridge
{
    public static bool TryRedirectExternalCommand(Type commandType, ExternalCommandData commandData, ref string message, ElementSet elements, out Autodesk.Revit.UI.Result result)
    {
        if (!TryGetRedirectAssembly(commandType, out var targetAssembly))
        {
            result = default;
            return false;
        }

        var targetType = targetAssembly.GetType(commandType.FullName!, throwOnError: true)!;
        var targetInstance = Activator.CreateInstance(targetType) ?? throw new InvalidOperationException($"Failed to create redirected command instance for '{targetType.FullName}'.");

        LogTrace($"CommandLoadContextBridge redirecting external command. commandType='{commandType.FullName}', source={RevisionUpdaterServices.DescribeAssemblyContext(commandType)}, target={RevisionUpdaterServices.DescribeAssemblyContext(targetAssembly)}");

        var redirectedMessage = message;
        result = ExecuteRedirectedCommand(targetAssembly, targetType, targetInstance, commandData, redirectedMessage, elements, out redirectedMessage);
        message = redirectedMessage;

        return true;
    }

    public static bool TryRedirectAvailability(Type availabilityType, UIApplication applicationData, CategorySet selectedCategories, out bool result)
    {
        if (!TryGetRedirectAssembly(availabilityType, out var targetAssembly))
        {
            result = default;
            return false;
        }

        var targetType = targetAssembly.GetType(availabilityType.FullName!, throwOnError: true)!;
        var targetInstance = Activator.CreateInstance(targetType) ?? throw new InvalidOperationException($"Failed to create redirected availability instance for '{targetType.FullName}'.");

        LogTrace($"CommandLoadContextBridge redirecting availability. availabilityType='{availabilityType.FullName}', source={RevisionUpdaterServices.DescribeAssemblyContext(availabilityType)}, target={RevisionUpdaterServices.DescribeAssemblyContext(targetAssembly)}");

        result = ExecuteInTargetContext(targetAssembly, () =>
        {
            var isCommandAvailableMethod = targetType.GetMethod(
                nameof(IExternalCommandAvailability.IsCommandAvailable),
                [typeof(UIApplication), typeof(CategorySet)])
                ?? throw new MissingMethodException(targetType.FullName, nameof(IExternalCommandAvailability.IsCommandAvailable));

            var invokeResult = isCommandAvailableMethod.Invoke(targetInstance, [applicationData, selectedCategories]);
            return invokeResult is bool availabilityResult
                ? availabilityResult
                : throw new InvalidOperationException($"Redirected availability '{targetType.FullName}' returned an unexpected result.");
        });

        return true;
    }

    private static bool TryGetRedirectAssembly(Type entryType, out Assembly targetAssembly)
    {
        var currentAssembly = entryType.Assembly;

#if NET8_0_OR_GREATER
        var currentLoadContext = AssemblyLoadContext.GetLoadContext(currentAssembly);
        if (!ReferenceEquals(currentLoadContext, AssemblyLoadContext.Default))
        {
            LogTrace($"CommandLoadContextBridge staying in current load context. entryType='{entryType.FullName}', current={RevisionUpdaterServices.DescribeAssemblyContext(currentAssembly)}");
            targetAssembly = currentAssembly;
            return false;
        }
#endif

        targetAssembly = AppDomain.CurrentDomain
            .GetAssemblies()
            .Where(x => !ReferenceEquals(x, currentAssembly))
            .Where(x => string.Equals(x.FullName, currentAssembly.FullName, StringComparison.Ordinal))
            .Where(x => x.ManifestModule.ModuleVersionId == currentAssembly.ManifestModule.ModuleVersionId)
#if NET8_0_OR_GREATER
            .OrderByDescending(x => !ReferenceEquals(AssemblyLoadContext.GetLoadContext(x), AssemblyLoadContext.Default))
#endif
            .FirstOrDefault()!;

        if (targetAssembly is null)
        {
            LogTrace($"CommandLoadContextBridge did not find an alternate assembly instance. entryType='{entryType.FullName}', current={RevisionUpdaterServices.DescribeAssemblyContext(currentAssembly)}");
            targetAssembly = currentAssembly;
            return false;
        }

        return true;
    }

    private static T ExecuteInTargetContext<T>(Assembly targetAssembly, Func<T> action)
    {
#if NET8_0_OR_GREATER
        var loadContext = AssemblyLoadContext.GetLoadContext(targetAssembly);
        if (loadContext is not null)
        {
            using (loadContext.EnterContextualReflection())
                return action();
        }
#endif

        return action();
    }

    private static Autodesk.Revit.UI.Result ExecuteRedirectedCommand(Assembly targetAssembly, Type targetType, object targetInstance, ExternalCommandData commandData, string message, ElementSet elements, out string redirectedMessage)
    {
        var workingMessage = message;
        var result = ExecuteInTargetContext(targetAssembly, () =>
        {
            var executeMethod = targetType.GetMethod(
                nameof(IExternalCommand.Execute),
                [typeof(ExternalCommandData), typeof(string).MakeByRefType(), typeof(ElementSet)])
                ?? throw new MissingMethodException(targetType.FullName, nameof(IExternalCommand.Execute));

            object?[] args = [commandData, workingMessage, elements];
            var invokeResult = executeMethod.Invoke(targetInstance, args);
            workingMessage = args[1] as string ?? workingMessage;
            return invokeResult is Autodesk.Revit.UI.Result commandResult
                ? commandResult
                : throw new InvalidOperationException($"Redirected command '{targetType.FullName}' returned an unexpected result.");
        });

        redirectedMessage = workingMessage;
        return result;
    }

    private static void LogTrace(string message)
    {
        try
        {
            NLog.LogManager.GetCurrentClassLogger().Trace(message);
        }
        catch
        {
            // Ignore logging failures in load-context bridge diagnostics.
        }
    }
}
