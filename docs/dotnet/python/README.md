# Python development

Write local Python tasks with the `assistant` library shipped with Assistant.
Do not install an unrelated PyPI package named `assistant`.

- [Quick start](QUICK_START.md) creates a single-file task with inputs.
- [VS Code setup](QUICK_START.md#vs-code-setup) finds the installed library without copying files.
- [VS Code debugging](DEBUGGING.md) attaches to CPython inside a task's executing process.
- [Host API stubs](API_STUBS.md) covers editor-only Revit, AutoCAD, Navisworks and Tekla definitions.
- [Args developer guide](ARGS_DEVELOPER_GUIDE.md) explains discovery, saved values,
  groups, validation and conditional fields.
- [Control reference](REFERENCE.md) maps Python controls to the shared form widgets.
- [Cookbook](COOKBOOK.md) contains complete input and layout examples.
- [Results](RESULTS.md) covers text, Markdown, HTML, empty results and `TaskRunState` statuses.
- [Variables and trigger data](VARIABLES.md) explains runtime values and inline source expansion.
- Platform guides cover [Assistant](PLATFORM_GUIDES/ASSISTANT.md),
  [Revit](PLATFORM_GUIDES/REVIT.md), [AutoCAD](PLATFORM_GUIDES/AUTOCAD.md),
  [Navisworks](PLATFORM_GUIDES/NAVISWORKS.md) and [Tekla](PLATFORM_GUIDES/TEKLA.md).

The generic controls use the same Assistant form renderer as .NET extensions.
Revit selectors, filters and value-copy fields require a Revit task. Local Python
scripts do not use the .NET extension publishing or Args upgrade pipeline.

## Runtime and dependencies

Select the engine in the task configuration. CPython supports compatible native
packages; IronPython does not support CPython native wheels. Examples use syntax
supported by both shipped engines.

For a file task, select the entrypoint directly:

```text
TaskFolder/
├── run.py
├── my_helpers/
├── site-packages/
└── data/
```

Assistant adds approved runtime and bundled library paths first, then the
entrypoint's folder and a compatible local dependency folder. It does not search
subfolders recursively. Inline scripts use their configured working directory,
not the temporary script folder.

Install dependencies before running the task:

```powershell
uv pip install --target site-packages <package>
```

Local tasks try `site-packages` before `.venv/Lib/site-packages`. Invalid candidates
produce warnings and are skipped. Environment selection is automatic. No installer runs during
execution. Installed artifact layouts remain strict; publishing is not implemented
by the local script creator.

Each invocation restores paths, working directory and streams. CPython also
restores injected host builtins. IronPython host builtins live for the engine's
lifetime. Task-local Python helpers reload between invocations, so two projects
can each import their own `task_logic.py`, and helper edits apply on the next run.
Installed dependencies and native libraries remain shared inside an integration
host. Use separate host processes for incompatible versions of those packages.

## Forms without a host connection

CPython task forms can load without a Revit, Tekla, AutoCAD or Navisworks
connection. Fields, nested groups, validation, static choices and saved values
remain available. Collectors that can run without the host still populate choices.
Offline discovery attempts each collector. If collection fails, it logs a warning
and leaves that field's choices empty while preserving its saved keys or default.
Open the form with a connected Revit host to collect Revit autofills.

Keep host API imports and active-model access inside `main`, or inside collectors.
Form construction must work without host objects. For a multi-file task, put the
form in a host-independent module and import `args` from it. This also lets the
form load while the host application is closed.
