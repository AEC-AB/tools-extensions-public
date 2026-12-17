# Revit Python tasks

For VS Code completion, see [Revit API stubs](../API_STUBS.md#revit).

Choose a Revit Python task and connect to the intended Revit instance. Python runs
in the integration process, allowing access to the live Revit API. Scripts that
change the model must obey Revit transaction and thread rules.

For an ordinary inline or file script:

```python
from Autodesk.Revit.DB import *

try:
    doc = __revit__.ActiveUIDocument.Document
    print(doc.Title if doc else "No active document.")
except AttributeError:
    print("No active document.")
```

For structured scripts, put document access inside `main`. Form discovery can run
before a live document is available. Do not capture a Document or Element in module
globals and assume it remains valid after a model switch.

Import Revit-specific form controls with:

```python
from assistant.revit import controls as revit_controls
```

ElementSelector returns element ID strings. Filter returns the shared filter
configuration. ValueCopy opens the existing Revit parameter/property editor with
the active document by default. These fields collect configuration; they do not
modify the model merely by existing in Args. See [the control reference](../REFERENCE.md#revit-controls).

Custom Python ValueCopy collectors are not supported. The .NET collector interface
is not a Python callback interface. No compiled extension DLL is required for the
built-in Python ValueCopy route.

## Dynamic choices

Generic `itemsCollector` callbacks receive an optional cancellation token, not a
Revit wrapper. Use the Revit autofill objects when collecting model choices:

```python
from assistant import controls
from assistant.integrations.revit import autofill


class Args(object):
    def __init__(self):
        self.level = controls.Options("Level").itemsCollector(autofill.OfClass("Level"))
```

Run collection through a Revit task connected to an open document. The built-in
collector supplies stable element UniqueId keys and display names, and checks
cancellation while enumerating elements. Read the selected value through the
documented control API, not by assuming it is an Element object.

For a custom collector, subclass `autofill._RevitAutofillBase` and implement
`on_collect(self, revit, cancellation_token=None)`. The base's `collect` method
supplies the Revit wrapper and token. Pass the collector instance to
`itemsCollector`, not the `on_collect` method. The wrapper is not injected into
an ordinary callback. Keep collection read-only and check cancellation in loops.

## Runtime

Use the platform's selected engine and compatible dependencies. Assistant does not
discover a Dynamo runtime because Dynamo happens to be installed. Revit in-process
execution does not isolate `sys.modules` or native libraries between tasks.
