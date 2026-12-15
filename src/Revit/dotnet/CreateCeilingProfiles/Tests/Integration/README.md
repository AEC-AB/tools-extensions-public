# Revit 2026 integration verification

This is an Assistant extension harness, not a standalone dotnet test project. It invokes the production extension inside Revit and checks actual DirectShape geometry and document changes.

`TestFilter: "parameter copy"` creates a temporary native ceiling in any verification model with a compound ceiling type. Verified in Revit 2026: Comments copied on creation, change and clearing to one profile and 36 plates; IDs and geometry retained; equal-value reruns report zero updates and no generated-element modifications. It also checks unconfigured values remain untouched and a single manually edited plate is repaired independently. All fixture changes roll back.

## Setup

1. Copy `Himling-baderomsflis test AKER.rvt` to a file whose name contains `verification`. Open the copy in Revit 2026 and connect Assistant MCP to that instance.
2. The source fixture has ten ceilings but no floors or loaded profile families. Run the adjacent `prepare-profile.cs.txt` through Assistant MCP's `run-csharp-script-revit` tool to load a rectangular verification profile. Adjust its template path if Revit content is installed elsewhere.
3. Load the user-supplied `CeilingProfile: CeilingProfile` family in the working copy for the built-in equivalence test. Run `extensions-run-project` with the absolute path to `Tests/Integration/Integration.csproj` and inputs `{"Profile":"Verification Profile: 24x30"}`.
4. Inspect the nested extension result's Status and DisplayText, not just the outer MCP transport status. Success reports zero failed tests.

Every test uses a rolled-back transaction group. The preparation script loads a family into the working copy; the tests themselves leave no generated floor fixtures or model edits behind. They restore the original selection. Existing profiles may be present or absent at the start. Do not use a production document for this harness.

## Coverage


- Current-template typed input fields, live profile/parameter collectors, optional default profile and finite signed allowance validation.
- Positive and negative allowances on ten ceilings and six floor fixtures: outward extent, inward clipping to measured depths, retained IDs, unchanged reruns, and preservation of existing output when clipping limits cross.
- Built-in default profiles on all ten ceilings and six floor fixtures with all profile families temporarily removed. Omitted/default, empty, null and whitespace selections produce equivalent no-op reruns without loading families.
- The user-supplied CeilingProfile and its built-in copy have equal profile/plate volumes across ten ceilings and six floor fixtures, with matching IDs preserved. Disabled hidden selections and enabled empty selections use the built-in section.
- Switching default/custom/default profiles changes and restores geometry while preserving ElementId and UniqueId on all sixteen hosts.
- All ten source ceilings: rectangular and staggered patterns, rotation and slopes.
- No-op runs preserve IDs and produce no generated-shape modification events, temporary view leaks or family-document leaks.
- Four fixture ceiling faces create exactly two temporary section views (the rotated pair has overlapping bounds), verified by a read-only test updater during transaction commit, with pattern segments returned for every host and no view left behind.
- Actual regeneration after pattern spacing edits preserves both ElementId and UniqueId on all ten ceilings and six floor fixtures, changes geometry and creates/deletes no output elements.
- Pattern segment lengths/gaps, spacing, angle, origin and shift regenerate only affected hosts.
- Uneven rows (repeating 1/2/3-foot gaps) and mixed pitches (2 and 3.5 feet with independent origins), on all ten ceilings and six floor fixtures. Measures actual perpendicular row gaps, checks no-op runs, and changes one row origin to verify selective regeneration across shared floor/ceiling patterns.
- Instance grid alignment moves without changing the host bounding box.
- Six temporary floor fixtures: rectangle, staggered pattern, opening, concave boundary, slope and circular perimeter. Checks nonzero volume, inward orientation and no-op behavior.
- A new floor opening invalidates generated geometry.
- Clipping allowances, copied parameters and removed patterns.
- Reloaded profile-family geometry changes the generated volume and signature.
- Legacy storage migrates without replacing the original shape; duplicate shapes are removed.
- Invalid profiles preserve existing output, missing hosts are cleaned up, and cancellation does not leave partial output.

The floor fixtures are generated because the supplied file contains no Floor elements. Test geometry checks do not constitute runtime verification of other Revit versions. The production project excludes these test sources; CI packages only the production extension.

## DirectShape plate verification

The DirectShape plate tests enable CreatePlateGeometry and cover all ten ceilings plus six floor fixtures, closed solid volume and placement into the host, boundaries/openings, type reuse, unchanged reruns, thickness changes with stable ElementId/UniqueId, isolation of shared types across hosts, native grid edits, repair of moved/deleted plates, disabled mode, invalid input and cancellation, missing patterns and orphan cleanup. Synthetic rectangle, rotated rectangle, concave and perforated footprints check geometry identity and volume. Set TestFilter to `DirectShape plates:` for these three groups. All model mutations roll back.

Set TestFilter to `subcategories` to verify Ceiling-category plates and types, independent Profiles/Plates visibility through native 3D export, preservation of native host visibility, scaled/tessellated fallback styles, stable output IDs and shared types on unchanged reruns. This covers ten ceilings and six generated floor fixtures; all plate placeholders belong to Ceilings. Existing profile geometry migrates to Profiles in place. Plate fixtures use the Ceiling category; development-only Generic Model plate prototypes are not part of a published schema migration.

Set TestFilter to `plate clearance` for measured plate sizing and configurable-margin regressions. A 300 mm grid with the built-in section must produce 296 mm plates against its 4 mm web, rather than 240 mm plates based on its 60 mm flange. A 3 mm margin per edge must reduce this to 290 mm. Tests cover ceiling/floor orientation, supporting-flange contact, profile material actually inside the plate body, finite dash-end clearance, profile signatures unchanged by margin edits, plate ID retention, no-op reruns and invalid-margin rejection without changing existing output.

## Linked-model verification

1. Create a new destination project with `verification` in its name and link the original AKER RVT directly into it. Keep exactly one loaded link instance at the start of this test.
2. Open the destination project and connect Assistant MCP to its Revit instance.
3. Run `extensions_run_project` with the absolute path to this `Integration.csproj` and inputs `{"TestFilter":"linked"}`. This selects the dedicated linked harness instead of the local ten-ceiling harness. It uses the built-in profile, enables 20 mm plates, and uses the default Top 0 mm / Bottom 10 mm allowances.
4. Inspect the nested result for success. The harness rolls back its model changes.

The linked harness checks filter selection, unchanged reruns, translated/rotated plate geometry, profile elevation, retained output UniqueIds, independent output for two instances of the same source model, mirrored-instance regeneration, and orphan cleanup after deleting one instance. The original fixture produced 10 profiles and 876 plates (886 output IDs).

Separate manual verification through computer use exercised the actual Select linked elements picker and Assistant's conditional Filter field/model/category controls. A linked ceiling was picked and its existing profile and 140 plates updated successfully. The saved destination model was then regenerated for all ten linked ceilings through the production By filter mode.

The source fixture contains no floors. Local generated floor fixtures are covered above; linked-floor runtime fixtures and other Revit years have not been verified by this linked harness.

Set TestFilter to `args migration` to verify legacy profile selection, signed/zero allowances, unchanged selection/copy/delete settings, disabled plates with current defaults, and preservation of nested development settings and explicit built-in profile selection.

Build the harness for Revit 2027 with `dotnet build Tests/Integration/Integration.csproj -c "Release 2027"` (requires the .NET 10 SDK). Alternatively pass `/p:MainRevitVersion=2027`. The referenced extension uses the same Revit version. Runtime tests need a licensed Revit 2027 session and a disposable copy of the fixture upgraded to 2027; never upgrade the original RVT.

## IFC/DWG verification

On the ten-ceiling AKER working copy, run the harness with:

```json
{ "TestFilter": "export ifc dwg", "IfcDwgFolder": "C:\\Tests\\IfcDwg" }
```

This exports `Ceilings.ifc`, grid-only `1. Etasje.dwg` and `2. Etasje.dwg`, and native reflected-ceiling-plan drawings with `_native` suffixes. A temporary eleventh ceiling on the second storey tests overlapping XY plans. Grid-only drawings contain the actual native pattern segments, flattened to Z=0. Model mutations roll back; exported files remain. Use a dedicated output directory: fixture exports overwrite their named outputs.

Then run with the same folder and `TestFilter: "ifc dwg:"`. Geometry tests compare imported IFC underside normals/heights and clipped DWG grid lengths with native ceilings, including rotation and slopes, and check explicit/ambiguous level assignments and temporary-document cleanup. Regeneration tests copy files to a unique subdirectory, change the IFC height by 500 mm and DWG grid position by 25 mm, and check selective regeneration, unchanged output IDs, reuse of available plate IDs, missing-file preservation and GlobalId-based orphan cleanup. The exported regression files remain for diagnosis; all destination-model edits roll back.

Native DWG exports may contain perimeter/other linework or non-linework hatches. The automated geometry comparison uses the grid-only drawings, not every entity in the native exports.

Set `TestFilter` to `imported geometry:` for three additional regression groups: closing 2 mm panel joints while retaining 20 mm gaps and different elevations; validating actual CAD precision-step plate outlines as closed solids with bounded area error; and generating clipped profiles around a tight straight perimeter jog.

The production Archicad T-A-200 IFC and three per-level DWGs were also run through Assistant MCP in Revit 2026. With the two ceiling linework layers, 2 mm panel joint gap and 1.5 mm plate margin, all 132 ceiling assemblies succeeded, producing 132 profiles and 4,330 plates. An unchanged rerun reported zero mutations and preserved all 4,462 UniqueIds. The result was inspected in Revit using computer use. These historical file-based tests used an internal document factory; file input properties are now internal and unavailable in the production form. Production generation reads already-placed sources instead. Project files remain local and are not included in the repository.

## Placed IFC link and imported-category collectors

Create a disposable model with `verification` in its name, link T-A-200 using Revit's IFC link workflow, and place its three floor-plan DWGs at their source origin. Import the two ceiling linework layers listed in the main README. Run `Integration.csproj` through Assistant MCP with `{"TestFilter":"placed ifc"}`.

Verified through Assistant MCP in Revit 2026: 132 profiles and 4,333 plates; all 4,465 IDs retained on unchanged and translated/rotated reruns, correct transformed plate centers, no temporary documents/views/imports, and output preserved for missing selections. All regression model edits roll back.

The harness checks the root collectors, removal of public file inputs, 132 generated profile hosts, plate counts, unchanged IDs, no temporary views/import documents, and preservation of the loaded link document. It translates and rotates the IFC link and CAD imports together, then checks in-place regeneration and transformed plate centers. Source elements are unpinned only inside the rolled-back test transaction. Missing-link/import selections must preserve output. All model changes roll back. This fixture uses actual Revit source placements, not an injected file loader.
