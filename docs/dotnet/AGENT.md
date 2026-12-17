# Extension documentation guidance

## Suggested reading order

After resolving `ExtensionDocsRoot`, read the documentation in this order:

1. `QUICK_START.md` for extension shape and execution model.
2. `ASSISTANT_MCP.md` when creating, testing, registering, publishing, or running an extension through Assistant.
3. The matching platform guide for runtime behavior (see the mapping below).
4. `ARGS_DEVELOPER_GUIDE.md` when changing configuration classes.
5. `COOKBOOK.md` for reusable implementation patterns.
6. `REFERENCE.md` for exact field syntax and validation rules.

Select the platform guide that matches the active extension template:

| Template | Guide |
| --- | --- |
| `AssistantAutomationExtension` | `PLATFORM_GUIDES/ASSISTANT.md` |
| `AutoCADAutomationExtension` | `PLATFORM_GUIDES/AUTOCAD.md` |
| `NavisworksAutomationExtension` | `PLATFORM_GUIDES/NAVISWORKS.md` |
| `RevitAutomationExtension` | `PLATFORM_GUIDES/REVIT.md` |
| `RevitAppExtension` | `PLATFORM_GUIDES/REVIT_APP_EXTENSION.md` |
| `TeklaAutomationExtension` | `PLATFORM_GUIDES/TEKLA.md` |
| `TeklaAppExtension` | `PLATFORM_GUIDES/TEKLA_APP_EXTENSION.md` |

## Integration API inspection

When the bundled extension docs do not cover a host API and the Assistant MCP server is reachable, call its `api_lookup` tool first. It reads the host assemblies installed on this machine and returns type and member signatures, enum values, `[Obsolete]` flags, and XML doc summaries. It reads metadata only and never loads host code, so no host needs to be running.

Set `application` to `revit`, `autocad`, `civil3d`, `plant3d`, `tekla`, or `navisworks`. The tool description lists which of them are installed and in which versions. `civil3d` and `plant3d` search the AutoCAD API as well as the vertical's own assemblies. `version` defaults to the connected host's version, or to the newest installed version when no host is connected.

Pick a `mode` for the question:

- `search` when you are unsure of a name.
- `type` to see a type's shape.
- `member` for the exact overloads before you write the call.
- `namespace` to browse a namespace.

```json
{"application":"revit","mode":"search","query":"family instance"}
{"application":"tekla","mode":"type","query":"BoltArray","member_kinds":["method","property"]}
```

The optional `include_inherited`, `include_docs`, `include_obsolete`, and `max_results` inputs set how much an answer carries. The tool covers only host versions that are installed on this machine and that the Assistant supports. It shows doc summaries only when the vendor ships the XML doc file beside the installed DLL. Revit 2026 does and most other hosts do not, so expect signatures without summaries. A `not_found` answer carries suggestions and says when the name exists in another installed version. That mismatch is the usual reason code breaks after a host upgrade.

Use `dotnet-inspect` when the Assistant MCP server is not reachable, or for assemblies `api_lookup` does not cover, such as NuGet packages and other non-host libraries. It also compares two assemblies with `dotnet-inspect diff`. Install it once when unavailable:

```powershell
dotnet tool install -g dotnet-inspect
```

Run `dotnet-inspect skill` before the first inspection in a task. Target the resolved local assembly or NuGet package, then use:

```powershell
# Find API names before guessing.
dotnet-inspect search "[PathToDll]" "FilteredElementCollector"

# Inspect a type's constructors, interfaces, methods, and properties.
dotnet-inspect type "[PathToDll]" "Autodesk.Revit.DB.Wall"

# Compare two assembly or package versions.
dotnet-inspect diff [SourceTarget] [DestinationTarget]
```

Use the default Markdown output for focused investigation. Add `--json`, `--tsv`, or `--table` for structured output. Use `-v:d` only when decompiled implementation context is needed.
