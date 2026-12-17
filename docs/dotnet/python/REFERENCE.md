# Control reference

Import generic controls with `from assistant import controls`. Existing classes and
positional constructor arguments remain supported. Prefer keyword arguments for
defaults and settings.

For CPython breakpoints, use `from assistant import debugging` and enter
`debugging.session(timeout=60, cancellation_token=cancellation_token)` inside
`main`. The context manager prints the process ID, waits for VS Code to attach by
process ID, and breaks on entry by default. `break_on_entry=False` disables that
initial pause. It requires a prepared task-local `debugpy` package and is not
supported by IronPython. See [VS Code debugging](DEBUGGING.md) for setup, process
lifetime and cleanup limits.

Most controls accept `tooltip`, `settings`, `isReadOnly=False` and `hint`.
Their common fluent methods are listed in the [Args guide](ARGS_DEVELOPER_GUIDE.md).

## Generic controls

| .NET field | Python construction | Runtime value |
|---|---|---|
| Text | `Text(label, defaultValue=None)` | String or `None`. |
| Url | `Url(label, defaultValue=None)` | URL string; add `validation.Url()` to validate it. |
| Integer | `Int(label, defaultValue=0)` | Integer. |
| Double | `Double(label, defaultValue=0.0)` | Float. |
| Boolean | `Bool(label, defaultValue=False)` | Boolean. |
| Options, single | `Options(label, defaultValue=None).setItems(items)` | Selected mapped value; dictionary choices keep a selected key/value pair. |
| Options, multiple | `Options(label, multiselect=True).setItems(items)` | List of mapped values; `.selected` is a list of keys. |
| Choice | `Choice(label, horizontal=True, defaultValue=None).setItems(items)` | Selected mapped value. |
| File | `FilePicker(label, fileExtensions=None, multiselect=False)` | Path, or paths for multiple selection. |
| Folder | `FolderPicker(label, multiselect=False, defaultPath=None)` | Folder path, or paths for multiple selection. |
| Save | `Save(label, extension, defaultPath=None)` | Destination path. |
| Date | `Date(label, now=False, defaultValue=None)` | Python datetime or `None`. |
| Color | `ColorPicker(label, red=0, green=0, blue=0)` | Color object with `R`, `G`, `B`, `A`. |
| Password | `Password(label, credentialApplicationName=None)` | Credential Manager application name, not the secret. |
| List | `List(label, defaultValue=None)` | Editable list. |
| Dictionary | `Dictionary(label, defaultValue=None)` | Editable dictionary. `setItems` supplies suggested values. |
| Autofill | `AutoFill(label).setItems(items)` | Text with suggested choices. |
| Stack | `Stack(label=None, fields=None, orientation='Horizontal')` | Child controls. |
| Section | `Section(label=None, fields=None, orientation='Vertical')` | Child controls in a card. |

`ComboBox`, `RadioButton` and `Browse` remain available for existing scripts.
`Options`, `Choice`, `FilePicker` and `FolderPicker` offer names matching the .NET
documentation without changing those older APIs.

`setItems` accepts a sequence or a key/value dictionary. The WPF form stores a
choice's key and display text in a FieldEntry. Python also accepts raw keys for
script defaults. Multiple choices use JSON arrays. Dictionaries use arrays of
`Key`/`Value` entries. Colors use JSON strings containing RGB or ARGB components,
matching the shared System.Drawing.Color widget.
The controls decode their own form values, so scripts should read
`.value`, not parse the task's serialized form data.

For `Options` and `Choice`, `defaultValue` takes a key, or a list of keys for
multiselect. The default applies when static items are assigned or a collector
returns its items. Saved selections override that default. Read the selected
runtime value through `.value` or `getValue()`; multiselect returns a list of
mapped values.

```python
mode = controls.Choice("Mode", defaultValue="ifc").setItems({"ifc": "IFC"})
assert mode.getValue() == "IFC"
assert mode.getFormValue() == "ifc"
levels = controls.Options("Levels", multiselect=True).setItems({1: "Level 1", 2: "Level 2"})
levels.setValueFromForm('["1", "2"]')
assert levels.getValue() == ["Level 1", "Level 2"]
assert levels.selected == [1, 2]
```

Numeric keys retain their original types when restored from the form's string
keys. Give choices unique string representations; keys such as `1` and `"1"`
cannot be distinguished in the form.

## Widget settings

| Control | Settings |
|---|---|
| Options | `MaxHeight`, `CompactMode`; multiselect selects the list-box widget. |
| Choice | `Orientation`: `Horizontal` or `Vertical`. |
| FilePicker / Save | `FileExtensions`: WPF filter such as `JSON files (*.json)\|*.json\|All files (*.*)\|*.*`. |
| FilePicker | `Multiselect`. |
| FolderPicker / Browse | `SelectFolder`. |
| Password | `ShowOnlyPassword`, `PasswordLabel`, `ApplicationLabel`. |
| Date | `ShowTime`. |
| Stack / Section | `Orientation`: `Vertical`, `Horizontal`, `Grid`, `HorizontalLastFill`, `HorizontalFirstFill`. |
| Section | `IsExpandable`, `IsExpanded`, optional numeric `Icon`, `ShowLabel`; `ShowAsCard` is true. |

Pass file filters through `fileExtensions`, or use the existing extension mapping
format, for example `{'json': 'JSON files', '*': 'All files'}`. A picker only selects
a path; your script decides whether to read or write the file.

`StackOrientation` and `ChoiceOrientation` expose the supported orientation names.
Section's constructor accepts `isExpandable=False`, `isExpanded=False`, `icon=None`
and `showLabel=False`. Common metadata is still available through fluent methods.

Password fields use Windows Credential Manager. Their serialized value identifies
the credential; it must not contain a password. Do not print credentials or store
them in script defaults, logs or results.

Date's `stringFormat` parses a string supplied by the script as a default. It does
not change the WPF date widget's display format. Form values use the shared
canonical date format so a custom default such as `01/02/2026` cannot change its
meaning when the form saves it.

## Validation checks

Import `from assistant import validation`. Each check accepts an optional
`errorMessage`.

| Check | Arguments before `errorMessage` |
|---|---|
| `Required` | None. |
| `Range` | `minimum, maximum`. |
| `StringLength` | `maximum, minimum=0`. |
| `RegularExpression` | `pattern`. |
| `Url` | None. |
| `EmailAddress` | None. |
| `MinLength` | `minimum`. |
| `MaxLength` | `maximum`. |
| `FileExtensions` | `extensions`, such as `"json,csv"`. |

`Check(checkType, **settings)` supports other DataAnnotations supported by the form
renderer. `checkType` is the full .NET attribute name. Settings use .NET property
names, such as `ErrorMessage`, `Minimum`, `Maximum` and `Pattern`.

## Revit controls

```python
from assistant.revit import controls as revit_controls
```

These controls require a Revit Python task. Their constructors do not call the
Revit API.

| Control | Construction | Runtime value |
|---|---|---|
| Element selector | `ElementSelector(label, multiSelect=False, defaultValue=None)` | List of element ID strings. |
| Filter | `Filter(label, categories=None, documents=None, useActiveDocument=False)` | CW.Core.Filter configuration dictionary. |
| Value copy | `ValueCopy(label, revitFilter=None, documentTitle=None)` | ValueCopyConfig configuration dictionary. |

ElementSelector uses `MultiSelect`. Filter supports `disableModelSelection`,
`disableCategorySelection`, `filterSet`, `filterMode`, `useAllCategoriesFromActiveView`
and a complete `defaultValue` configuration. The widget provides the model/category
selection UI; a Python script must still use the resulting filter deliberately.

ValueCopy uses the existing Revit parameter/property providers. `revitFilter` limits
their context; the default uses the active document. An omitted `documentTitle`
uses the active document. The saved configuration contains `Sources`, `Transforms`,
`Composes` and `Targets`. Preserve the widget's complete configuration, including
its .NET type metadata. The control does not run value copying by itself.

Custom Python ValueCopy source/target callbacks are not supported. This differs from
the compiled .NET extension collector API. Do not provide an extension DLL path to
use the Python adapter.

## Cancellation

Assistant injects `cancellation_token` into the script execution scope. Use it in a
two-argument `main(args, cancellation_token)` when the task performs long work:

```python
def main(args, cancellation_token):
    for item in read_items():
        cancellation_token.throw_if_cancellation_requested()
        process(item)
    return "Done"
```

The token has `is_cancellation_requested` and
`throw_if_cancellation_requested()`. Cancellation is cooperative. Existing
`main(args)` functions remain supported.

Collectors can accept an optional token as their last argument. Generic callbacks
use `collector(cancellation_token=None)` and receive no host argument.
Revit autofill objects implement `on_collect(self, revit, cancellation_token=None)`;
their base supplies the wrapper. Pass the autofill object to `itemsCollector`, not
its `on_collect` method. See the [Revit collector example](PLATFORM_GUIDES/REVIT.md#dynamic-choices).
Existing zero-argument generic callbacks and Revit autofill methods that accept
only `revit` remain supported. Check the token inside loops that enumerate host
objects. The token wrapper accepts `None`, which is useful for local tests.
