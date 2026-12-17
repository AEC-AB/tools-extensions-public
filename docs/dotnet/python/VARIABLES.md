# Variables and trigger data

Use the runtime APIs to read values as data. They avoid Python quoting problems
when values contain quotes, backslashes or newlines.

## Assistant variables

Read and update action-file variables through the `assistant` library:

```python
from assistant import variables

project_name = variables.get("ProjectName")
print(project_name)
variables.set("LastProcessedName", project_name)
```

Inline Python source also supports `${{ ProjectName }}` and non-trigger built-ins
such as `%Assistant.File.Path.Folder%`. Assistant expands these before executing
the source. An inserted value becomes part of the Python code, so it must be valid
Python in that position. Prefer `variables.get(...)` for user-provided values.

Trigger-derived values are not safe for `${{ ... }}` source substitution. Assistant
cannot infer that an arbitrary user variable was built from trigger data, so it keeps
trigger tokens literal when they occur inside another variable. Read trigger data
through `context.GetTrigger()` and pass the returned fields as ordinary values.

Do not rely on source-text substitution inside a selected `.py` file. Use the
runtime APIs so the same code works as an inline script or a file script.

## File triggers

Assistant does not expand these placeholders into Python source:

- `%Assistant.Triggers.File.Path%`
- `%Assistant.Triggers.File.Name%`
- `%Assistant.Triggers.File.Extension%`

They remain literal even when included in another variable's value. A file name
in a watched folder can contain quotes or Python code; inserting it into source
would allow that name to change what the script executes.

Read trigger data from the injected `context` instead:

```python
trigger = context.GetTrigger()

if trigger is None:
    print("No file trigger is available for this run.")
else:
    print(trigger.FilePath)
    print(trigger.FileName)
    print(trigger.FileExtension)
```

Check for a missing trigger when the action can also be run manually. Pass the
returned values to file APIs as data; do not pass them to `eval` or `exec`.

See [Quick start](QUICK_START.md) for script entrypoints and
[Results](RESULTS.md) for returning task output.
