# Host API stubs for VS Code

Stubs describe host types for editor completion and type analysis. They do not
implement the APIs or let standalone Python connect to an Assistant host.
Use the [VS Code setup](QUICK_START.md#vs-code-setup) for the Assistant library,
then add a host-specific editor path from this guide.

## Keep stubs out of runtime paths

Store stubs outside the task folder, for example under
`${env:LOCALAPPDATA}/AssistantDev`. Add them only to
`python.analysis.extraPaths` or a dedicated editor stub configuration.
Do not put them in the task's `site-packages`, `.venv/Lib/site-packages`, working
directory or runtime `PYTHONPATH`. Assistant can discover those runtime folders;
Python-style stub packages can then shadow the real host APIs.

Use one stub set for each namespace and target host version. Combining different
Revit versions or several `Autodesk` stub trees can produce conflicting results.
Treat community signatures as hints, not proof that a method exists in your
installed host. Check the matching vendor API reference before executing code.

## Revit

[pyrevit-stubs-26](https://pypi.org/project/pyrevit-stubs-26/) provides unofficial
Revit 2026 and pyRevit typing/autocomplete definitions. Despite the package name,
the Revit API definitions can help edit Assistant scripts; the pyRevit runtime
and its helpers are not part of Assistant.

Install the editor files into a separate folder from a PowerShell terminal:

```powershell
python -m pip install --target "$env:LOCALAPPDATA/AssistantDev/RevitStubs/2026" pyrevit-stubs-26
```

Merge these editor paths into `.vscode/settings.json`:

```json
{
  "python.analysis.extraPaths": [
    "${env:LOCALAPPDATA}/Assistant/apps/Assistant/CLI/Resources/PythonModules/Assistant",
    "${env:LOCALAPPDATA}/AssistantDev/RevitStubs/2026"
  ]
}
```

This describes imports such as `from Autodesk.Revit.DB import Wall`.
For another Revit version, select the corresponding package and use a separate
versioned folder. Do not install several versions into the same editor directory.
The command downloads third-party files during editor setup, not task execution.

## AutoCAD and Navisworks

[RAEN-DT/PyNetLibrary](https://github.com/RAEN-DT/PyNetLibrary#-stub-usage)
contains Python-style .NET API definitions under `02_PyNet Stubs/Autodesk`,
including AutoCAD and Navisworks namespaces. These are a community reference
source, not an Assistant runtime dependency or a certified host-version stub pack.

Keep a checkout outside your task folders:

```powershell
git clone https://github.com/RAEN-DT/PyNetLibrary.git "$env:LOCALAPPDATA/AssistantDev/PyNetLibrary"
```

For an AutoCAD or Navisworks workspace, use:

```json
{
  "python.analysis.extraPaths": [
    "${env:LOCALAPPDATA}/Assistant/apps/Assistant/CLI/Resources/PythonModules/Assistant",
    "${env:LOCALAPPDATA}/AssistantDev/PyNetLibrary/02_PyNet Stubs"
  ]
}
```

The root must contain `Autodesk`, not point directly to `Autodesk/AutoCAD` or
`Autodesk/Navisworks`. The repository also includes other hosts and `System`
definitions; avoid competing stub sets in the same workspace. Its files are
Python-style references, so completion and inferred types may be incomplete.
This source has not been validated with Assistant or Pylance. Confirm API versions
and signatures against the SDK for your installed host.

[PyRx](https://github.com/CEXT-Dan/PyRx) also supplies AutoCAD stubs, but for its
own native bindings. They are not substitutes for Assistant's
`Autodesk.AutoCAD.*` .NET API imports.

## Tekla

[gtalarico/ironpython-stubs](https://github.com/gtalarico/ironpython-stubs)
includes a legacy `Tekla.Structures` stub tree under `release/stubs/Tekla`.
The [Model definitions](https://github.com/gtalarico/ironpython-stubs/blob/master/release/stubs/Tekla/Structures/Model/__init__.py)
identify the source assembly as version `2017.0.0.0`. They are an older reference,
not verified completion for current Tekla versions.

For legacy reference use, keep the repository outside the task folder:

```powershell
git clone https://github.com/gtalarico/ironpython-stubs.git "$env:LOCALAPPDATA/AssistantDev/ironpython-stubs"
```

Add `${env:LOCALAPPDATA}/AssistantDev/ironpython-stubs/release/stubs` to
`python.analysis.extraPaths` in the Tekla workspace. That root contains `Tekla`.
The collection includes other legacy namespaces, so do not combine it with newer
stub sets for those same namespaces. It has not been validated with Assistant or
Pylance. For current development, check the
[Tekla Open API reference](https://developer.tekla.com/tekla-structures).

## One codebase for multiple host versions

Keep each project focused on one integration. Use the same entrypoint and source
files across supported versions of that host, with a separate editor workspace
for each version. For example, a Revit project can use:

```text
MyRevitScript/
├── run.py
├── helpers/
│   └── revit_compat.py
├── revit-2025.code-workspace
└── revit-2026.code-workspace
```

Select `run.py` in each Revit Python task. Assistant adds its containing directory
to the import paths, so it can import `helpers`. Keep form discovery free of host
operations and other side effects. Place execution-time host API imports and
operations inside `main()` or helpers called by it.

Where APIs differ between versions, keep the version checks and differing calls
in a compatibility helper such as `helpers/revit_compat.py`. Check the running
host's version or API capabilities there. Stub settings do not select the runtime
or make an API compatible. Test the same script inside each supported host version,
and test calculations separately without host APIs.

### Select one editor configuration at a time

Create a `.code-workspace` file for each supported host version. Each workspace points to
the same source folder but selects its own stub paths. See
[VS Code workspaces](https://code.visualstudio.com/docs/editing/workspaces/workspaces).

For example, save this as `revit-2026.code-workspace` in the project root:

```json
{
  "folders": [{ "path": "." }],
  "settings": {
    "python.analysis.extraPaths": [
      "${env:LOCALAPPDATA}/Assistant/apps/Assistant/CLI/Resources/PythonModules/Assistant",
      "${env:LOCALAPPDATA}/AssistantDev/RevitStubs/2026"
    ]
  }
}
```

Create a corresponding workspace for Revit 2025 with its version-matched stub
directory. Open the workspace file for the version you are editing.
An AutoCAD, Navisworks or Tekla project can use the same per-version approach,
with the stub sources and limitations described above. Keep those integrations
in separate projects. Do not load competing versions of the same namespace in
one workspace.

Keep version-specific `python.analysis.extraPaths` out of the shared
`.vscode/settings.json`. Folder settings can override workspace settings. See
[VS Code settings precedence](https://code.visualstudio.com/docs/configure/settings).

### Keep runtime dependencies compatible

A shared codebase does not guarantee that one dependency folder works for every
host version. Native packages must match the certified Python version,
architecture and ABI used by each supported host version. Validate dependencies
for each selected engine and runtime profile; the host year alone does not
determine compatibility. Keep editor stubs out of all runtime package paths.

## Version-matched definitions

If the available files are outdated or incomplete, generating `.pyi` definitions
from the exact host SDK assemblies is an alternative. This guide does not provide
or certify a generator. Generation tooling must match the host's .NET runtime and
dependencies; do not load host assemblies or initialize a foreign Python runtime
inside a production host merely to generate editor files.

Keep any generated files editor-only, review overloads and generic signatures,
and refresh them when the host version changes. Installing stubs does not change
Assistant's certified runtime, selected integration connection or API thread rules.
