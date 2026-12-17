# Python cookbook

## Inputs, choices and grouped layout

This complete script uses generic controls and returns text. Choice dictionaries
map stored keys to display values. Select defaults after supplying the choices.

```python
from assistant import controls, validation


class Args(object):
    def __init__(self):
        self.report = controls.Section("Report", fields={
            "name": controls.Text("Name", defaultValue="Example")
                .addCheck(validation.Required()),
            "count": controls.Int("Count", defaultValue=1)
                .addCheck(validation.Range(1, 20))
        }, isExpandable=True, isExpanded=True)
        self.mode = controls.Choice("Mode").setItems({
            "brief": "Brief", "full": "Full"
        }).setValue("brief")
        self.formats = controls.Options("Formats", multiselect=True).setItems({
            "csv": "CSV", "json": "JSON"
        }).setValue(["csv"])
        self.output = controls.FolderPicker("Output folder")


args = Args()


def main(args):
    return "Name: {0}\nCount: {1}\nMode: {2}\nFormats: {3}".format(
        args.report.name.value,
        args.report.count.value,
        args.mode.value,
        ", ".join(args.formats.value or [])
    )


if __name__ == "__main__":
    result = main(args)
```

## Collected choices with a default

This complete script registers a collector and selects a default by its stored key.
Saved selections take precedence over the default.

```python
from assistant import controls


def collect_samples(cancellation_token=None):
    if cancellation_token is not None:
        cancellation_token.throw_if_cancellation_requested()
    return {"clean": "Clean sample", "review": "Sample with warnings"}


class Args(object):
    def __init__(self):
        self.sample = controls.Options("Sample", defaultValue="clean").itemsCollector(collect_samples)


args = Args()


def main(args, cancellation_token):
    cancellation_token.throw_if_cancellation_requested()
    return "Selected: {0} (key: {1})".format(args.sample.value, args.sample.getFormValue())


if __name__ == "__main__":
    result = main(args, cancellation_token)
```

The initial selection is `Clean sample`, stored as `clean`. The callback runs when
Assistant loads the form or hydrates a saved selection, not when Args registers it.
You can also use `.itemsCollector(collect_samples).setValue("clean")`; selection
waits until the choices are collected. Do not call a host collector yourself from
the Args constructor. See [dynamic choices](ARGS_DEVELOPER_GUIDE.md#dynamic-choices)
for cancellation and Revit collector guidance.

## Files and folders

Add these fields inside Args:

```python
self.input = controls.FilePicker("Input", fileExtensions={"json": "JSON"})
self.inputs = controls.FilePicker("Inputs", fileExtensions={"csv": "CSV"},
                                  multiselect=True)
self.output = controls.Save("Output", extension={"json": "JSON"})
self.folder = controls.FolderPicker("Folder")
```

Check that a required input exists before opening it. A Save picker does not write
anything and does not create parent directories.

## Additional field types

```python
self.website = controls.Url("Website").addCheck(validation.Url())
self.date = controls.Date("Date", now=True)
self.color = controls.ColorPicker("Color", red=32, green=128, blue=192)
self.notes = controls.List("Notes", defaultValue=["First note"])
self.credential = controls.Password("Credential",
                                   credentialApplicationName="ExampleService")
```

The password field identifies a Windows Credential Manager entry. Do not use its
value as a password or include it in a report containing secrets.

## Sibling imports

Create `my_helpers/__init__.py` beside `run.py`:

```python
def heading(name):
    return "Report: " + name
```

Then import it in `run.py`:

```python
from my_helpers import heading
```

No `sys.path` edits are needed. For inline scripts, set the working directory to
the helper folder's parent. See [runtime and dependencies](README.md#runtime-and-dependencies).

## Revit form widgets

Use these only in a Revit task:

```python
from assistant.revit import controls as revit_controls


class Args(object):
    def __init__(self):
        self.elements = revit_controls.ElementSelector("Elements", multiSelect=True)
        self.filter = revit_controls.Filter("Filter", useActiveDocument=True)
        self.copy = revit_controls.ValueCopy("Value copy")
```

Add the same `args`, `main` and final guard as in the quick start. Element values
are ID strings, not live Revit Element objects. Filter and value-copy values are
configuration dictionaries, not executable Python callbacks. See the
[Revit guide](PLATFORM_GUIDES/REVIT.md) before changing a model.
