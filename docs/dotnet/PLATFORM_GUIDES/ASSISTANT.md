# Assistant Extensions: Platform Guide

This guide covers Assistant-specific patterns for writing extensions that run in the Assistant application environment.

## Quick Reference

- **Extension interface:** `IAssistantExtension`
- **Execution context:** Assistant core; no host application API access
- **Variable binding:** Read/write workflow variables
- **Typical use cases:** Data transformation, file processing, orchestration logic

## What Is an Assistant Extension?

Assistant extensions are the default choice for extensions that do not depend on Revit/AutoCAD/Tekla/Navisworks host APIs.

Choose an Assistant extension when your logic is primarily:

- External service/tool integration (for example StreamBIM, INFRA, Excel, REST APIs)
- Data/file processing outside a host model API
- Workflow orchestration and cross-system automation

If your extension must access a host application's model/document/selection/UI APIs, use that host's platform extension type instead (Revit/AutoCAD/Tekla/Navisworks).

## Getting Started

See [Quick Start](../QUICK_START.md) for a basic extension example. This guide covers Assistant-specific patterns.

## Variable Binding

Assistant extensions can read and write workflow variables.

### Reading Variables

```csharp
public async Task<IExtensionResult> RunAsync(
    IAssistantExtensionContext context,
    MyArgs args,
    CancellationToken cancellationToken)
{
    // Your extension receives the Args
    // Perform your work

    return Result.Text.Succeeded("Done");
}
```

## CollectorType in Assistant Extensions

For fields that support `CollectorType` (`ICollectorTypeAttribute`), use the shared `CW.Assistant.Extensions.Contracts.Collectors.IAsyncAutoFillCollector<TArgs>` interface for collectors that do not need an Assistant or integration API. These collectors run outside the host process, so the same extension can load and collect items when Revit, AutoCAD, Navisworks, or Tekla is not open.

- `TextField`: collector is optional and used only for suggestions.
- `OptionsField` and `ChoiceField`: when property type is not enum, provide `CollectorType` so the UI has items to pick from.
- If property type is enum, enum values are used automatically and collector is optional.

Example:

```csharp
using CW.Assistant.Extensions.Contracts.Collectors;

[TextField(
    Label = "Text input with AutoFill",
    CollectorType = typeof(CustomAutoFillCollector))]
public string? AutoFillTextInput { get; set; }

internal class CustomAutoFillCollector : IAsyncAutoFillCollector<AssistantDemoExtensionArgs>
{
    public Task<Dictionary<string, string>> GetAsync(
        AssistantDemoExtensionArgs args,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, string>();
        for (int i = 1; i <= 5; i++)
        {
            result.Add($"Key{i}", $"Display value {i}");
        }

        return Task.FromResult(result);
    }
}
```

Use the integration-specific collector interfaces when the collector needs host API objects. Those collectors are sent to the integration and run on its API queue. Host-independent collectors receive one shared Args instance, which collectors must treat as read-only, and are limited to five unique concurrent executions per parser request.

See [Collector interfaces and execution](../REFERENCE.md#collector-interfaces-and-execution) for the complete interface catalog and method signatures.

The former `CW.Assistant.Extensions.Assistant.Collectors.IAsyncAutoFillCollector<TArgs>` interface is retained for compatibility and marked obsolete. Migrate by using the contracts namespace and renaming `Get` to `GetAsync`. Do not import both namespaces without qualifying the interface name.

### Refreshing collector values

Set `TriggerProperties` on the field attribute. The parser stores normalized full paths and removes duplicates. In a nested group, `Name` first means `Group.Name`; if that path does not exist, it falls back to the root `Name`. Prefix a path with `$.` to force root lookup, such as `$.ProjectName`.

The parser rejects missing paths, self-triggered fields, and dependency cycles. Contextual collectors can read the normalized paths and values from `AutoFillCollectorContext.TriggerValues`.

## Integration-Specific Patterns

*(Content to be added based on Assistant SDK patterns)*

---

For comprehensive reference, see [Args Developer Guide](../ARGS_DEVELOPER_GUIDE.md).
