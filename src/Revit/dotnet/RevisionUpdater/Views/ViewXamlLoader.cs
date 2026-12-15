using System;
using System.Diagnostics;
using System.IO;
using System.IO.Packaging;
using System.Net.Mime;
using System.Reflection;
#if NET8_0_OR_GREATER
using System.Runtime.Loader;
#endif
using System.Windows;
using System.Windows.Markup;

namespace RevisionUpdater.Views;

internal static class ViewXamlLoader
{
    private static readonly BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly MethodInfo? ApplicationGetResourceOrContentPartMethod =
        typeof(Application).GetMethod(
            "GetResourceOrContentPart",
            StaticFlags,
            binder: null,
            types: new[] { typeof(Uri) },
            modifiers: null);

    private static readonly MethodInfo? XamlReaderLoadBamlMethod =
        typeof(XamlReader).GetMethod(
            "LoadBaml",
            StaticFlags,
            binder: null,
            types: new[] { typeof(Stream), typeof(ParserContext), typeof(object), typeof(bool) },
            modifiers: null);

    private static readonly PropertyInfo? PackAppBaseUriProperty =
        typeof(Application).Assembly
            .GetType("System.Windows.Navigation.BaseUriHelper")?
            .GetProperty("PackAppBaseUri", StaticFlags);

    public static void LoadComponent(object component, string xamlResourcePath)
    {
        var assembly = component.GetType().Assembly;
        var resourceLocator = CreateRuntimeResourceLocator(assembly, xamlResourcePath);

        SetContentLoaded(component);

        try
        {
            using var _ = EnterContextualReflection(assembly);
            EnsureResourceAssembly(assembly);
            Application.LoadComponent(component, resourceLocator);
            return;
        }
        catch (Exception primaryException)
        {
            Trace.WriteLine($"ViewXamlLoader.LoadComponent: Application.LoadComponent failed for '{xamlResourcePath}' in '{assembly.FullName}'. {primaryException}");

            try
            {
                using var _ = EnterContextualReflection(assembly);
                EnsureResourceAssembly(assembly);
                LoadComponentWithReflectionFallback(component, resourceLocator);
                Trace.WriteLine($"ViewXamlLoader.LoadComponent: reflected LoadBaml fallback succeeded for '{xamlResourcePath}' in '{assembly.FullName}'.");
                return;
            }
            catch (Exception fallbackException)
            {
                Trace.WriteLine($"ViewXamlLoader.LoadComponent: reflected LoadBaml fallback failed for '{xamlResourcePath}' in '{assembly.FullName}'. {fallbackException}");
                throw new InvalidOperationException(
                    $"Failed to load XAML resource '{xamlResourcePath}' from assembly '{assembly.FullName}'.",
                    new AggregateException(primaryException, fallbackException));
            }
        }
    }

    private static void LoadComponentWithReflectionFallback(object component, Uri resourceLocator)
    {
        if (ApplicationGetResourceOrContentPartMethod == null)
        {
            throw new MissingMethodException(typeof(Application).FullName, "GetResourceOrContentPart(Uri)");
        }

        if (XamlReaderLoadBamlMethod == null)
        {
            throw new MissingMethodException(typeof(XamlReader).FullName, "LoadBaml(Stream, ParserContext, Object, Boolean)");
        }

        var packagePart = ApplicationGetResourceOrContentPartMethod.Invoke(null, new object[] { resourceLocator }) as PackagePart
            ?? throw new InvalidOperationException("WPF returned a null PackagePart for the requested XAML resource.");

        var contentType = new ContentType(packagePart.ContentType);
        using var stream = packagePart.GetStream();

        var parserContext = new ParserContext
        {
            BaseUri = CreateAbsoluteResourceUri(resourceLocator)
        };

        try
        {
            XamlReaderLoadBamlMethod.Invoke(null, new object[] { stream, parserContext, component, true });
        }
        catch (TargetInvocationException ex) when (ex.InnerException != null)
        {
            throw new InvalidOperationException(
                $"Reflected LoadBaml failed for '{resourceLocator}'. Content-Type: '{contentType}'.",
                ex.InnerException);
        }
    }

    private static Uri CreateRuntimeResourceLocator(Assembly assembly, string xamlResourcePath)
    {
        var normalizedPath = xamlResourcePath.Replace('\\', '/').TrimStart('/');
        return new Uri($"/{assembly.GetName().Name};component/{normalizedPath}", UriKind.Relative);
    }

    private static Uri CreateAbsoluteResourceUri(Uri resourceLocator)
    {
        var packAppBaseUri = PackAppBaseUriProperty?.GetValue(null) as Uri;
        if (packAppBaseUri != null)
        {
            return new Uri(packAppBaseUri, resourceLocator);
        }

        var resourcePath = resourceLocator.OriginalString.StartsWith("/", StringComparison.Ordinal)
            ? resourceLocator.OriginalString
            : "/" + resourceLocator.OriginalString;

        return new Uri($"pack://application:,,,{resourcePath}", UriKind.Absolute);
    }

    private static void EnsureResourceAssembly(Assembly assembly)
    {
        if (Application.ResourceAssembly == null)
        {
            Application.ResourceAssembly = assembly;
        }
    }

    private static void SetContentLoaded(object component)
    {
        var field = component.GetType().GetField("_contentLoaded", InstanceFlags);
        if (field?.FieldType == typeof(bool))
        {
            field.SetValue(component, true);
        }
    }

    private static IDisposable? EnterContextualReflection(Assembly assembly)
    {
#if NET8_0_OR_GREATER
        return AssemblyLoadContext.GetLoadContext(assembly)?.EnterContextualReflection();
#else
        return null;
#endif
    }
}
