# Assistant MCP for extension development

The Assistant MCP server provides project creation, inspection, execution, registration, publishing, ScriptBox capability discovery, and host API lookup tools. It complements the offline extension docs. It does not replace `ExtensionDocsRoot` for versioned guidance.

## Configure the server

Add this server to the active agent framework's MCP configuration:

```json
{
  "servers": {
    "assistant": {
      "type": "stdio",
      "command": "assistant",
      "args": ["mcp"]
    }
  }
}
```

Use these tools when their named task applies. Inspect metadata or capability schemas before executing or publishing.

## Project creation

| Tool | Use |
| --- | --- |
| `extensions-get-available-templates` | List extension templates before choosing a scaffold. |
| `extensions-create-from-template` | Create an extension project from a selected template. |

## Project understanding and local testing

| Tool | Use |
| --- | --- |
| `extensions-get-project-metadata` | Read a local project's metadata, schema, and expected arguments. |
| `extensions-run-project` | Run a local extension project with structured inputs. |
| `run-csharp-script-revit` | Run a C# script in Revit on the Revit UI thread against the active document. |
| `run-csharp-script-autocad` | Run a C# script in AutoCAD against the active document. |
| `run-csharp-script-tekla` | Run a C# script in Tekla Structures against the open model. |
| `run-csharp-script-navisworks` | Run a C# script on the Navisworks UI thread to read or change the open model. |

## Extension registration and publishing

| Tool | Use |
| --- | --- |
| `extension-register-from-project` | Register a private extension from a local project for testing. |
| `extension-publish-from-project` | Build, version, and publish a local extension project. |

## Typed ScriptBox capabilities

| Tool | Use |
| --- | --- |
| `scriptbox_describe` | Read typed API declarations. Describe a selected extension by its exact API name to load its input schema and stable task template. |
| `scriptbox_query` | Run read-only discovery, such as `return await extensions.search("export", 10)`. Commands are rejected. |
| `scriptbox_execute` | Run a bounded script after the MCP caller approves this tool call. Approval lets the script call `integrations.connect` and `integrations.disconnect`, and read local paths that are not on a fixed drive, such as a network share. |

Discover stable extensions with `extensions.search` and inspect the selected API with `scriptbox_describe`. A published extension runs as a task in an action, built from the task template `scriptbox_describe` returns. ScriptBox does not run extensions. The intent text describes the request. The MCP caller must enforce approval before `scriptbox_execute` runs.

## Host API lookup

| Tool | Use |
| --- | --- |
| `api_lookup` | Read verified type and member signatures from the host assemblies installed on this machine. |

## Safe workflow

1. Use `extensions-get-available-templates` before creating a project.
2. Use `extensions-get-project-metadata` before running a local project.
3. Use `extensions-run-project` for local validation.
4. Use `extension-register-from-project` before exercising a private registered extension.
5. Use `extension-publish-from-project` only when the extension is ready to distribute.

For Revit, Tekla, AutoCAD and Navisworks API signatures, use `api_lookup`. Use `dotnet-inspect` against the resolved assembly only when the Assistant MCP server is not reachable or the assembly is not a host API. `AGENT.md` covers both.
