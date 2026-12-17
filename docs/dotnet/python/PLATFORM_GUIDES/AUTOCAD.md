# AutoCAD Python tasks

For editor references and their limits, see [AutoCAD API stubs](../API_STUBS.md#autocad-and-navisworks).

Choose an AutoCAD Python task and connect to the intended AutoCAD instance. Generic
Args controls and results work as described in the [quick start](../QUICK_START.md).
Revit-specific form widgets are not available.

An ordinary script can inspect the active document:

```python
from Autodesk.AutoCAD.ApplicationServices import Application

doc = Application.DocumentManager.MdiActiveDocument
print(doc.Name if doc else "No active document.")
```

For a structured script, put this work inside `main` and return text instead of
printing it if desired. Follow the AutoCAD API's transaction and document-lock
requirements when modifying drawings. Do not keep document objects across tasks.

Host Python runs in-process. Prepare packages compatible with the selected engine;
restoring import paths does not unload modules or native libraries.
