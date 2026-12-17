# Navisworks Python tasks

For editor references and their limits, see [Navisworks API stubs](../API_STUBS.md#autocad-and-navisworks).

Choose a Navisworks Python task and connect to the intended instance. Generic
Args controls and results use the [shared Python contract](../QUICK_START.md).
Revit-specific form widgets are not available.

An ordinary script can inspect the active document:

```python
from Autodesk.Navisworks.Api import Application

doc = Application.ActiveDocument
print(doc.Title if doc and not doc.IsClear else "No active document.")
```

Put API access inside `main` for structured scripts. Check that a model is loaded
before using its contents. Keep host objects within their valid invocation context.

Navisworks Python executes in-process. Dependency folders change package lookup;
they do not provide an independent interpreter or native-library isolation.
