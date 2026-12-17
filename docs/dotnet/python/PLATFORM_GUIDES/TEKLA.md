# Tekla Python tasks

For legacy editor definitions and current-version limits, see [Tekla API stubs](../API_STUBS.md#tekla).

Choose a Tekla Python task and select the intended integration connection. Keep
Tekla API work inside the selected Tekla process. Do not create an independent
sidecar connection to choose an instance by process name.

An ordinary script can inspect the connected model:

```python
from Tekla.Structures.Model import Model
import os

model = Model()
if model.GetConnectionStatus():
    print(os.path.basename(model.GetInfo().ModelPath))
else:
    print("No active model.")
```

For structured scripts, create and access the model inside `main`. Generic Args
controls and results use the [shared Python contract](../QUICK_START.md).
Revit-specific widgets are not available.

Each Tekla process has its own Python runtime. Local dependency loading does not
isolate modules or native libraries within that process. Complete process/session
identity validation remains separate work from the folder resolver and form library.
