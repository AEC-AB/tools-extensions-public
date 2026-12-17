# Args developer guide

## Discovery and execution

Use the [single-file structure](QUICK_START.md). Assistant loads the module and
constructs Args to discover its controls. It hydrates saved values before collecting
dynamic choices when collection is available. CPython host forms parsed in the worker
run host-independent collectors. Failed collectors produce warnings and empty choices;
their saved keys and defaults remain available. At execution
it hydrates the inputs and calls `main(args)`. Scripts
that need to stop during long work can declare `main(args, cancellation_token)` instead.
The same token is available as the injected `cancellation_token` global.
Keep model edits, network calls and file writes inside `main`.

Each instance attribute on Args should be a control. Use `.value` to read a field.
For item controls backed by a dictionary, `.selected` identifies the selection and
`.value` contains the associated values. Use strings for option keys and display
values. Store stable keys, not display labels that change each run.

The final main guard is part of discovery. Do not put other statements inside it.
Module imports and definitions still run during discovery. This is a form-loading
convention, not a security boundary. Keep host API imports and active-model access
inside `main` or collectors so forms can load without a host connection.

## Saved fields

Assistant stores form inputs in the task configuration. A top-level field uses its
attribute name as the key. A grouped child uses its full path, such as
`options.name`. Read it as `args.options.name.value`.

Renaming an attribute changes its saved key. Keep names stable when updating a
script used by saved actions. Local Python scripts have no automatic ArgsVersion
migration hooks; handle any input migration explicitly.

## Common metadata

All controls support these chainable methods:

| Method | Purpose |
|---|---|
| `setHint(text)` | Sets the field's hint. |
| `setToolTip(text)` | Sets hover help. `setTooltip` remains available. |
| `setHelperText(text)` | Adds helper text below the field. |
| `setIsReadOnly(bool)` | Prevents user edits. |
| `setVisibility(expression)` | Controls visibility through the form DSL. |
| `setIsEnabled(expression)` | Controls enabled state through the form DSL. |
| `setWidth(width)` | Sets layout width. |
| `setShowLabel(bool)` | Shows or hides the label. |
| `setChecks(checks)` / `addCheck(check)` | Adds shared form validation checks. |
| `setSetting(name, value)` | Sets a renderer-specific option. |

Fields are editable by default. Do not pass an `enabled=True` constructor argument.
Use `setIsEnabled` when another field should control whether editing is allowed.

```python
from assistant import controls, validation


class Args(object):
    def __init__(self):
        self.advanced = controls.Bool("Advanced", defaultValue=False)
        self.count = (
            controls.Int("Count", defaultValue=1)
            .addCheck(validation.Range(1, 100))
            .setHelperText("Choose between 1 and 100.")
            .setIsEnabled("advanced")
        )
```

Visibility and enabled expressions use the shared form DSL, not Python syntax.
Examples include `advanced`, `count >= 3`, `mode == 'Expert'`, and
`advanced && count > 0`. Use `&&`, `||` and `!` rather than Python's Boolean words.

## Validation

Import `assistant.validation` and attach checks to controls. The checks map to
.NET DataAnnotations used by the shared form renderer. They are not Python
decorators and do not replace validation inside `main` for external data.

```python
self.name = controls.Text("Name").setChecks([
    validation.Required("Enter a name."),
    validation.StringLength(80, minimum=1)
])
self.website = controls.Url("Website").addCheck(validation.Url())
```

See the [reference](REFERENCE.md) for check signatures and settings.

## Groups

Use Stack for a row or other layout and Section for a card. Children are a
dictionary of stable names to controls. Nested groups use dotted property paths.

```python
self.options = controls.Section("Options", fields={
    "name": controls.Text("Name", defaultValue="Example"),
    "enabled": controls.Bool("Enabled", defaultValue=True)
}, isExpandable=True, isExpanded=True)
```

Read `args.options.name.value` in `main`. Group controls do not themselves
represent a scalar input. Avoid child names that collide with group members,
such as `fields`, `settings` or `value`; those names cannot use attribute access.

## Dynamic choices

Item controls support `setItems` and the existing collector methods. A collector
must be safe to call while loading the form. Do not modify the model while
collecting choices. Values that require a live host must be collected only in the
matching integration context. A collector can accept one optional
`cancellation_token` argument and call `throw_if_cancellation_requested()` inside
long loops. Existing zero-argument collectors and Revit autofill methods that only
accept `revit` remain supported. Revit autofill objects supply the host wrapper;
ordinary callbacks do not receive it. See the
[Revit collector example](PLATFORM_GUIDES/REVIT.md#dynamic-choices) for registration.

```python
from assistant import controls


def collect_samples(cancellation_token=None):
    if cancellation_token is not None:
        cancellation_token.throw_if_cancellation_requested()
    return {"clean": "Clean sample", "review": "Sample with warnings"}


class Args(object):
    def __init__(self):
        self.sample = controls.Options("Sample", defaultValue="clean").itemsCollector(collect_samples)
```

`defaultValue` is a dictionary key, not its display text. When collection is available, Assistant collects the
choices before applying the default. The constructor registers the callback without
calling it. Saved form values override the default on Reload and execution.
In `main`, `args.sample.value` is the selected display value, and
`args.sample.getFormValue()` is its stored key. For multiple selections, use
`multiselect=True` and a list of default keys.

Cancellation is cooperative. `cancellation_token.is_cancellation_requested` reports
the host state, and `throw_if_cancellation_requested()` lets the host stop the task at
a safe point. The wrapper also works with `None` in local unit tests.

## Runtime limits

CPython and IronPython share the form contract. Package compatibility and host API
availability remain engine-specific. Revit controls reject other integration
contexts. Password fields store a credential application name, not a password in
the action file. Read the [control reference](REFERENCE.md) before using their value.
