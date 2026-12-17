# Debugging Python in VS Code

Use `assistant.debugging.session` to opt into CPython debugging from a task.
VS Code injects debugpy into the selected process and attaches by process ID.
The helper does not open a TCP listener, connect to an endpoint, launch another
copy of your script, or move host API work to another thread. This helper is not
supported by IronPython.

## Prepare the project

Install Microsoft's Python Debugger extension in VS Code. Prepare `debugpy` in
your script folder before execution, using Python matching the task runtime:

```powershell
uv pip install --python 3.13 --target site-packages debugpy
```

The current platform runtime uses CPython 3.13.12 x64. Match the actual runtime
profile when it changes. A compatible local `.venv` can also supply `debugpy`,
but sibling `site-packages` takes precedence. Check environment warnings if the
package cannot be imported. Do not install packages from the running task.

VS Code's Python Debugger extension injects debugpy into the selected process.
The task keeps using the already active Assistant or integration runtime. The
helper does not activate a venv or replace the interpreter.

## Attach from VS Code

Create `.vscode/launch.json` in your script folder:

```json
{
  "version": "0.2.0",
  "configurations": [
    {
      "name": "Attach to Assistant Python task",
      "type": "debugpy",
      "request": "attach",
      "processId": "${command:pickProcess}",
      "justMyCode": true
    }
  ]
}
```

Put the session inside `main`, not at module level or in `Args.__init__`:

```python
from assistant import controls, debugging


class Args(object):
    def __init__(self):
        self.name = controls.Text("Name", defaultValue="World")


args = Args()


def main(args, cancellation_token):
    with debugging.session(timeout=60,
                           cancellation_token=cancellation_token):
        message = "Hello " + args.name.value
        return message


if __name__ == "__main__":
    result = main(args, cancellation_token)
```

Select CPython and run the task in Assistant. Select **Attach to Assistant
Python task** in VS Code and press F5. VS Code then opens its process picker.
Choose the exact process that is running the task. For an in-process integration,
choose the selected Revit, AutoCAD, Navisworks, or Tekla process. For an
Assistant-only task, choose the `CW.Assistant.ExtensionParser` process created
for that run, not the Assistant viewer. The helper prints its process ID when the
host forwards task output immediately, but output can be buffered until the
invocation ends. Use the process picker or Task Manager's Details view to verify
the PID and command line instead of waiting for printed output. The helper pauses
on entry by default. Set breakpoints in your code, inspect variables, step or
continue. Use `break_on_entry=False` to rely only on your breakpoints.

The process picker uses the operating system's process permissions. Run VS Code
with enough permission to inspect and inject into the selected host or worker.
Task Manager can show the PID and command line when several host or worker
processes are running. Attaching to the Assistant viewer does not debug the
separate parser process.

The attach wait checks the task cancellation token. If VS Code does not inject
debugpy and attach before `timeout`, the task fails with a timeout error. Once a
breakpoint pauses Python, continue it in VS Code to allow cooperative task
cancellation to run.
Task-level timeouts still apply; allow enough time for manual stepping.

Remove the session call before publishing or unattended execution. Debugging is
an explicit development operation, not a saved task setting or an automatic
environment-variable override.

## Process and lifetime

Revit, AutoCAD, Navisworks and Tekla tasks use the debugger in their executing
integration process. Pausing Python can make the host UI unresponsive. Keep all
host API calls on the execution thread. Do not move model access into a background
thread to keep the UI responsive.

Assistant-only CPython tasks execute in a disposable ExtensionParser process.
Attach while that invocation is waiting. The parser exits after the invocation,
so attach again for the next run. Attaching to the Assistant viewer will not
debug the parser's Python code.

The debugger runs with the selected process's permissions. Keep VS Code and the
host on the same machine, and choose the process that owns the task. A process
attach can pause the host UI and can execute code in the host process.
In-process integrations share `sys.modules`, native libraries, and the host
runtime with the task. The helper does not isolate or unload them.

The session restores the calling thread's trace and profile hooks on exit,
including errors and cancellation. It does not unload debugpy, its background
threads or imported modules. It does not provide module or native-library
isolation.

## Breakpoints and troubleshooting

- Prefer file-based tasks for debugging. Breakpoints must target the same physical
  source file the task executes. API stubs and `.pyi` files are not executed.
- Inline tasks execute a temporary `.py` file. A breakpoint in a different saved
  copy will not match that temporary file. Use a file task when you need stable
  source paths.
- Form discovery does not call `main`. A session inside `main` therefore does not
  debug discovery or collectors that run before it. A custom collector can put a
  session around its own work, but it must receive the discovery cancellation token
  and you must attach to the process handling that request.
- If `debugpy` is missing, prepare it in the selected task-local environment and
  check rejection warnings. Installing it globally for VS Code does not make it
  available to Assistant's clean runtime paths.
- If the process picker cannot show or attach to the printed process ID, check
  that VS Code has permission to inspect the host and that the task is still
  waiting inside `debugging.session`.
- The helper requires CPython. Select that engine rather than IronPython.

See Microsoft's [Python debugging guide](https://code.visualstudio.com/docs/python/debugging)
and the [debugpy API](https://github.com/microsoft/debugpy) for debugger behavior.
