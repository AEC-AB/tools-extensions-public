# Assistant Python tasks

Use an Assistant Python task for work that does not require a live CAD/BIM API.
The [quick start](../QUICK_START.md) works without a host connection. Generic
controls and [typed results](../RESULTS.md) use the same form and result contracts
as integration tasks.

Assistant CPython tasks run in an isolated ExtensionParser process with the shipped runtime.
Do not assume that a Python interpreter installed by the user supplies packages.
Prepare compatible dependencies in the task folder's `site-packages`, or use a
compatible local `.venv`. IronPython remains available for existing tasks.

Do not use Revit selectors, filters or ValueCopy fields in Assistant-only tasks.
For host work, choose that integration's Python task and connect to the intended
host instance. An Assistant worker does not provide live host API objects.
