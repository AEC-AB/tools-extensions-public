# Quick start

Use the file task's **Create project** command for a project with tests and
dependency metadata. You can also write a folder containing only `run.py`.
Select it in a Python task with inline mode off. No metadata file is required.

New projects include `pyproject.toml`, `task_logic.py`, `tests/test_task_logic.py`,
`data/`, VS Code settings, a README, `AGENTS.md`, and `.agents/skills`.
The entrypoint contains form inputs. The helper contains pure Python logic
covered by the tests. Project creation is
offline and requires no .NET SDK, Python installation or uv.

`AGENTS.md` directs coding agents to the installed Python docs and type definitions.
The project skills cover docs lookup, Args changes, execution, and README updates.
Their docs lookup uses
`%LOCALAPPDATA%\Assistant\apps\Assistant\Resources\ExtensionDocs\python`,
or the matching Viewer build's `Resources/ExtensionDocs/python` directory.
The project references these docs without copying the manual or the `assistant` library.

Use `uv lock`, `uv sync --locked` and `uv run --locked pytest` to resolve dependencies
and run tests. Add dependencies with `uv add <package>`. Commit the generated
`uv.lock`; it is not fabricated by the creator. See the
[uv dependency workflow](https://docs.astral.sh/uv/concepts/projects/sync/).

The project layout is intended for both local tasks and Python extensions.
Python publishing and registration are separate follow-up work. The creator
does not assign a store ID or generate `.extension/extensionId.txt`.

```python
from assistant import controls


class Args(object):
    def __init__(self):
        self.name = controls.Text("Name", defaultValue="World")


args = Args()


def main(args, cancellation_token):
    cancellation_token.throw_if_cancellation_requested()
    return "Hello " + args.name.value


if __name__ == "__main__":
    result = main(args, cancellation_token)
```

Assistant detects this structure, creates the Name input and passes the saved
value to `main`. Use Reload after editing the input definitions. Run the task to
display the returned text.

Keep `args = Args()` at module level. Assistant injects `cancellation_token` for the
execution scope. A two-argument `main(args, cancellation_token)` can check it between
long operations. Keep the final guard exactly as shown, with
`result = main(args, cancellation_token)`. The one-argument `main(args)` form remains
supported. The token is cooperative, so a script must check it while it works.
An ordinary script without this structure still executes normally, but does not
provide this Args form or return contract.

Put work that changes files or a host model inside `main`. Form discovery runs
imports and constructs Args, but does not call `main`. Imports and constructors
are not sandboxed and can have side effects.

Read [the Args guide](ARGS_DEVELOPER_GUIDE.md) for richer inputs and
[results](RESULTS.md) for Markdown or HTML output.

## VS Code setup

For breakpoints and stepping inside Assistant or an integration, see
[VS Code debugging](DEBUGGING.md). Editor import paths alone do not enable debugging.

Reference the installed Assistant library without copying its files. Open your
script folder in VS Code and install Microsoft's Python and Pylance extensions.
Open **Preferences: Open Workspace Settings (JSON)** and merge these settings
into `.vscode/settings.json`:

```json
{
  "python.defaultInterpreterPath": "${env:LOCALAPPDATA}/Assistant/dependencies/python/python.exe",
  "python.analysis.extraPaths": [
    "${env:LOCALAPPDATA}/Assistant/apps/Assistant/CLI/Resources/PythonModules/Assistant"
  ],
  "python.terminal.useEnvFile": true
}
```

Point to the folder containing `assistant`, not to `assistant` itself or to
`controls.py`. `python.analysis.extraPaths` enables editor import resolution and
completion; it does not change Python's runtime search path.
See the [Python settings reference](https://code.visualstudio.com/docs/python/settings-reference).

After updating from Assistant 26.11, open `.vscode/settings.json` in your existing
Python project. In `python.analysis.extraPaths`, change
`apps/Assistant/Resources/PythonModules/Assistant` to
`apps/Assistant/CLI/Resources/PythonModules/Assistant`, keeping your existing
installation root. If you set `PYTHONPATH` for VS Code terminals in `.env` or in
the file selected by `python.envFile`, make the same change there.
If `.agents/skills/docs-routing/SKILL.md` sets `$assistantModuleRoot` to the old
path, update it there too.

New projects default to Assistant's bundled CPython interpreter. If VS Code has
already selected the global interpreter for this folder, run **Python: Select
Interpreter**, choose **Enter interpreter path**, and select
`%LOCALAPPDATA%\Assistant\dependencies\python\python.exe`. When IT installed
Assistant for all users, the interpreter is in
`C:\Program Files\Assistant\dependencies\python\python.exe` instead. The default
setting does not override a saved workspace selection.

Do not install dependencies into this shared runtime. Use a project-local
development environment for pytest and other tools; the embedded runtime may
not include pip or venv. Selecting this interpreter does not provide a Revit,
AutoCAD, Navisworks or Tekla API context. Run host scripts through Assistant and
use [debugger attachment](DEBUGGING.md) for host debugging.

To make the library available to Python in new VS Code terminals, create a `.env`
file in the script folder:

```dotenv
PYTHONPATH=${LOCALAPPDATA}/Assistant/apps/Assistant/CLI/Resources/PythonModules/Assistant
```

Use `${LOCALAPPDATA}` in `.env`, not the Windows command-shell syntax
`%LOCALAPPDATA%`. VS Code settings use `${env:LOCALAPPDATA}` instead.
The [Python environment extension](https://github.com/microsoft/vscode-python-environments/blob/main/src/features/execution/envVarUtils.ts)
expands `${VARIABLE}` references in environment values. The
[VS Code variable reference](https://code.visualstudio.com/docs/reference/variables-reference)
describes the settings syntax.

VS Code's default `python.envFile` points to `${workspaceFolder}/.env`. If you
keep the file elsewhere, set `python.envFile` to that location. Open a new
terminal after changing the configuration. Check the resolved library path:

```powershell
python -c "import assistant; print(assistant.__file__)"
```

These settings let you edit scripts that use `from assistant import controls`.
They do not load .NET assemblies or create a host connection. Run scripts using
`assistant.results` or Revit, AutoCAD, Navisworks or Tekla APIs through the
matching Assistant task. Pylance may still report unresolved managed imports;
finding the Python package does not provide type information for .NET APIs.
The `.env` file configures VS Code, not Assistant's task execution environment.

The Assistant library ships `.pyi` type definitions and a `py.typed` marker.
Pylance uses them from the same `python.analysis.extraPaths` directory. No separate
Assistant stub download is needed. These files describe controls, validation,
variables, result properties and Revit helpers without loading .NET assemblies
in the editor. Fluent control methods retain the concrete control type:

```python
from assistant import controls, validation

name = controls.Text('Name', defaultValue='Example').setIsEnabled(True)
name.addCheck(validation.Required())
```

The editor can infer `name` as `controls.Text` and its `value` as `str | None`.
Dynamic option values, variables and host-native objects use `Any` where their
type depends on the script or host. Type definitions do not change execution or
validate values at runtime. The runtime files retain IronPython-compatible syntax.

For host API completion, see [host API stubs](API_STUBS.md). Keep those editor
definitions separate from runtime dependencies and from the `.env` `PYTHONPATH`.

When developing against this repository instead of the installed release, replace
both library paths with the full path to
`src/assistant/CW.Assistant.Infrastructure/Resources/PythonModules/Assistant`
in your checkout. This keeps the editor on the version you are changing.
