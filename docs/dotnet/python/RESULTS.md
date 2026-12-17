# Task results

Return a string for a text result. Return `None` or use an ordinary print-only
script to use captured output. When returning a typed result, Assistant supplies
the task identity and retains execution diagnostics and captured Python output.
An explicit failure status on a typed result is preserved.

The following functions can replace `main` in the [quick start](QUICK_START.md).

## Task status

Import result types and the `TaskRunState` wrapper from `assistant.results`.
Assign a state to the returned result's `Status` property.
Do not return the enum alone or assign a string such as `"Failed"`.

```python
from assistant.results import TextTaskResult, TaskRunState


def main(args):
    output = TextTaskResult()
    if not args.name.value:
        output.Text = "Enter a name before running the task."
        output.Status = TaskRunState.Failed
    else:
        output.Text = "Hello " + args.name.value
        output.Status = TaskRunState.Succeeded
    return output
```

Use a terminal state for a completed invocation:

- `Succeeded`: the task completed successfully.
- `PartiallySucceeded`: the task completed with warnings or incomplete work.
- `Failed`: the task failed.
- `Cancelled`: the task was cancelled.
- `Skipped`: the task did not perform its work.
- `TimedOut`: the task exceeded its allowed time.

The wrapper's members map to the existing runtime enum values without manual
conversion. `assistant.results` is available inside Assistant's Python runtime.
Existing direct .NET imports remain supported.

The Python runner preserves these explicit states on text, Markdown, HTML and
no-content results in both CPython and IronPython. If you leave `Status` unset,
the runner reports `Succeeded` after normal completion. `Waiting` and `Running`
are intermediate states and also become `Succeeded` when the script returns.
Setting `TimedOut` reports a result; it does not configure an execution timeout.
Runner cancellation, exceptions and task-level error policies still apply.

For example, return a Markdown report with warnings:

```python
from assistant.results import MarkdownTaskResult, TaskRunState


def main(args):
    output = MarkdownTaskResult()
    output.Markdown = "# Report\n\nSome items could not be processed."
    output.Status = TaskRunState.PartiallySucceeded
    return output
```

## Text

```python
from assistant.results import TextTaskResult


def main(args):
    output = TextTaskResult()
    output.Text = "Hello " + args.name.value
    return output
```

## Markdown

```python
from assistant.results import MarkdownTaskResult


def main(args):
    output = MarkdownTaskResult()
    output.Markdown = "# Report\n\nThe task completed."
    return output
```

## HTML

```python
from System import String
from System.Collections.Generic import List
from assistant.results import HtmlTaskResult


def main(args):
    output = HtmlTaskResult()
    output.Body = "<h1>Report</h1><p>The task completed.</p>"
    output.Styles = List[String]()
    output.Styles.Add(
        "body { background: var(--cw-background); "
        "color: var(--cw-foreground); font-family: system-ui; }"
    )
    return output
```

`Styles` contains raw CSS without `<style>` tags. `Scripts`, when needed, is a
`List[String]` of raw JavaScript without `<script>` tags. Use the injected
`--cw-*` theme variables rather than fixed light-theme colors. Escape user text
before inserting it into HTML; do not treat input strings as trusted markup.

## No content

```python
from assistant.results import NoContentTaskResult


def main(args):
    return NoContentTaskResult()
```

Returning a string or typed result does not append `print` output to its body.
Captured output remains in the task's Python output data. An exception fails the
task, and earlier environment warnings remain attached to the failed result.
