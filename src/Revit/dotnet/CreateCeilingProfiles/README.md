# Ceiling and floor pattern profiles

Generate profiles along a ceiling's bottom-surface or floor's top-surface model pattern and perimeter. Use the built-in default or choose a loaded profile family. The output is one DirectShape per host, in the host's category. Optional DirectShape plates create individual solid ceiling plates or floor tiles in the clear areas between profiles.

## Quick start

1. Open the destination model in Revit and connect Assistant to that Revit instance.
2. Choose a **Selection mode** using the table below.
3. Leave **Use profile family** off to use the built-in Ceiling Profile, or enable it and select a profile family/type loaded in the destination model.
4. Enable **Create plates** if you also want individual plate/tile placeholders. Set their thickness; no plate family is required.
5. Review **Additional (mm)**, optionally choose parameters to copy, and run the extension.
6. Rerun after editing a host, pattern, grid alignment, link position or profile family. Changes are detected when the extension runs; there is no background updater.

### Selection modes

| Mode | What it processes |
| :--- | :--- |
| **Select Elements** | Ceilings and floors picked in the active model when the action runs. Finish the Revit selection to continue. |
| **Preselected** | Ceilings and floors already selected in the active model. Other element types are ignored. |
| **By filter** | Hosts returned by Assistant's Revit filter. The **Filter** field appears only in this mode. Choose the current model and/or loaded linked models, categories, and optional parameter rules. |
| **Select linked elements** | Individual ceilings and floors picked inside loaded links when the action runs. Finish the Revit selection to continue. |
| **IFC ceilings and DWG grids** | Ceiling boundaries and elevations from an architectural IFC, combined with grid linework from one or more DWGs per level. |

For a linked model, use **By filter → Edit Filter → Models → Browse** to choose the linked document, then select **Ceilings** and/or **Floors** under Categories. Filtering a linked document processes every placed instance of that document. Use **Select linked elements** to pick particular hosts in a particular instance.

### Settings and defaults

| Setting | Default | Behavior |
| :--- | :--- | :--- |
| Selection mode | Select Elements | Choose the source hosts. |
| Use profile family | Off | Off uses the built-in section. On shows the separate profile selector. An empty profile selection also uses the built-in section. |
| Create plates | Off | Create solid placeholders between profiles. Turning this off leaves existing plates in place. |
| Plate thickness (mm) | 20 | Visible only when Create plates is enabled. Range: 0.1–1000 mm. |
| Plate margin (mm) | 1 | Extra clearance per plate edge from the profile inside the plate body. Visible only when Create plates is enabled. Range: 0–1000 mm. |
| Additional Top (mm) | 0 | Signed allowance at the host's upper clipping limit. |
| Additional Bottom (mm) | 10 | Signed allowance at the host's lower clipping limit. |
| Parameters to copy | None | Copy selected host values to profiles and enabled plates where matching writable destination parameters exist. |
| Delete orphaned profiles | Off | Remove managed profiles and plates whose source host or link has been deleted. Output for unloaded links is preserved. |

Defaults apply to new configurations. Existing saved Assistant actions retain their saved values.

## Profile section and clipping allowances

Top and Bottom share the **Additional (mm)** row and accept finite positive, zero or negative values:

| Allowance | Positive value | Negative value |
| :--- | :--- | :--- |
| Top | Extend the upper clipping limit above the top face. | Trim inward below the top face. |
| Bottom | Extend the lower clipping limit below the bottom face. | Trim inward above the bottom face. |

For example, Bottom **10 mm** permits the profile to extend 10 mm below the host; Bottom **-5 mm** trims it 5 mm above the lower face. On slopes these distances are measured perpendicular to the host. The allowances clip the existing section; they do not move or stretch it. In the profile's local coordinates, positive Top on floors corresponds to negative local Y; on ceilings this applies to positive Bottom.

If the limits meet/cross or exclude the entire profile, that host reports an error and retains its existing output. Removing a selected host's model pattern removes its obsolete profiles regardless of the orphan-cleanup setting.

The built-in section reproduces **CeilingProfile: CeilingProfile** from the verification model: a 60 mm wide, 3 mm thick flange at Y = -3 to 0 mm; a 4 mm wide upper web extending to Y = 53 mm; and a 1 mm wide lower stem extending to Y = -23 mm. Its origin and orientation match the family. Existing host clipping still applies: with zero allowances only the portion inside the host is retained. To retain the full lower stem, use at least 23 mm Additional Bottom for ceilings or Additional Top for floors. No family is loaded or edited in built-in mode. A hidden family selection is ignored when the toggle is off; a selected missing family produces an error when the toggle is on. Regeneration preserves existing element IDs.

## Solid plates with shared DirectShape types

Enable **Create plates** to generate every clear plate area as a solid, including rectangles, edge cuts, concave plates and holes. No family is required. **Plate thickness (mm)** defaults to 20 mm (allowed range 0.1–1000 mm), measured into the host from its surface; it is independent of the profile clipping allowances. The option is off by default and leaves existing plate geometry unchanged when off. Plate thickness is visible only when this option is checked. Plates use the **Ceilings** category, including plates generated from floor patterns, and serve directly as placeholders for lights and other objects. Legacy family markers from earlier versions are left untouched; new runs create only DirectShape plates.

**Plate margin (mm)** adds clearance from the vertical profile faces, per plate edge. It defaults to **1 mm per edge**, accepts finite values from 0 to 1000 mm, and is visible only when Create plates is checked. Positive values shrink plates at joints, finite dash ends, perimeters and openings. Changing this setting recalculates plates without changing profile geometry; matching plates retain their IDs and equal resulting outlines continue to share types.

Plate sizing uses the part of the profile that intersects the actual plate thickness and the active clipping limits. A supporting flange below the plate is excluded, including mere contact at its upper face. The built-in profile therefore uses its **4 mm vertical web**, rather than the **60 mm lower flange**, for ordinary 20 mm plates. Between 300 mm grid lines this gives **296 mm** clear plate dimensions at zero margin, **294 mm** with the default 1 mm margin, or **290 mm** with a 3 mm margin at each edge. Profile material genuinely inside the plate body still reserves its full width. If the profile does not intersect that body, the host reports an error and retains existing output; review the profile, thickness and clipping allowances.

### Categories and visibility

| Output | Element category | Geometry subcategory |
| :--- | :--- | :--- |
| Ceiling profiles | Ceilings | Profiles |
| Floor profiles | Floors | Profiles |
| All plate placeholders and shared plate types | Ceilings | Plates |

The extension creates these subcategories when needed and reuses existing ones with the same names. Control them under **Visibility/Graphics → Model Categories**, or set their graphics in Object Styles. Profiles and Plates have independent visibility, leaving native host ceilings/floors visible. DirectShapes keep their top-level element category; the subcategory is assigned to their geometry, including clipped, scaled and tessellated geometry.

Profiles also share a **Profiles** DirectShape type within each category. Select one profile, then right-click **Select All Instances → In Entire Project** to select all profiles of that category without the plates. Geometry remains unique to each host. Running the extension upgrades older untyped profiles in place, even when their geometry is unchanged, preserving their element IDs.

Existing profiles acquire the Profiles subcategory on their next run while retaining their IDs. Plate output is published in the Ceilings category from its first release; no migration from development-only Generic Model plate prototypes is provided. Ordinary plate regeneration retains IDs.

Matching local outlines and thicknesses share a single DirectShapeType throughout the document, across ceilings/floors and rotated copies. Quarter-turn equivalent shapes reuse a type; equal bounding dimensions alone are insufficient for irregular shapes with different cuts or openings. Definition coordinates and thickness are normalized to 0.01 mm to suppress numerical noise; curved source boundaries retain the plate calculation’s 0.1 mm chord approximation. Analytic extrusions are used where possible. Sub-tolerance corners are constructed at a larger scale and transformed back without changing dimensions; a solid-only tessellated fallback handles remaining short edges.

On rerun, existing plates are matched by plate identity, then nearby position on the same host/face, then remaining same-face plates after larger layout changes. Geometry and type changes update those elements in place. New plate regions create new elements; surplus old regions are removed. Changing one host never edits a shared type’s geometry for other hosts: it assigns another matching type. Unused extension-owned plate types are removed after a successful run. Removing a selected host’s model pattern removes its plates when geometry generation is enabled; orphan cleanup also covers plate geometry. All changes for a host are atomic with its profiles.

The actual exported finite pattern segments determine plate areas, including uneven rows, staggered joints and dash gaps; the extension does not assume a regular lattice or extend dashed joints into imaginary divisions. Disconnected spaces are separate plates. Plate calculations run fresh whenever the option is enabled; no pattern cache is used. There is a 10,000-instance limit per host.

The packaged NetTopologySuite 2.6.0 dependency performs planar footprint operations; keep its DLL alongside the extension DLL. See `THIRD-PARTY-NOTICES.txt`.

## Plate alignment origin

Version 1.0.5 places each plate geometry instance's origin at the center of the lower face's bounding rectangle, measured in the plate plane. Local +Z points outward/downward; the solid extends along local -Z. For ceilings this is the exposed host surface; for floors it is one plate thickness below the host's top surface. Sloped plates follow the face normal.

Read the DirectShape's geometry instance, rather than a family LocationPoint:

```csharp
using var geometry = plate.get_Geometry(new Options());
var instance = geometry.OfType<GeometryInstance>().Single();
Transform frame = instance.Transform;
XYZ bottomCenter = frame.Origin;
XYZ plateXAxis = frame.BasisX;
XYZ upwardNormal = -frame.BasisZ;
```

This enables programmatic center alignment; it creates no family reference plane or UI snapping point. For irregular or perforated plates the bounding-box center may lie outside the solid. Shared types use a canonical orientation, so the axes describe the plate definition rather than a particular source hatch direction.

Rerun with DirectShape plates enabled to migrate existing output. Matching instances retain their IDs through SetShape/type reassignment; centered definitions remain shared. Geometry retains its world position within the existing 0.01 mm definition precision. Types used by unprocessed hosts remain intact.

## Configuration layout

The profile toggle and selector temporarily use separate root fields because Assistant does not populate nested collector fields. Collector bindings use the compatibility attribute separately from typed field metadata to avoid desktop Revit API loading errors. The selector is hidden when Use profile family is off. The Create plates label belongs to the StackField, aligning its unlabeled checkbox with the other controls. The plate toggle and thickness share a HorizontalLastFill row; Top and Bottom share the Additional (mm) row. Script inputs use root profile settings and nested Plates and Allowances settings. Args version 2 automatically upgrades saved unversioned configurations through Assistant: root AdditionalTop/AdditionalBottom move into Allowances, and a selected profile enables Use profile family. Legacy zero allowances remain zero instead of adopting the new 10 mm Bottom default. Existing nested Allowances/Plates and explicit profile toggle values from development builds are preserved. New configurations use the current defaults. New scripts should use this nested format:

```json
{
  "Mode": "Preselected",
  "UseFamily": true,
  "Profile": "CeilingProfile: CeilingProfile",
  "Plates": {
    "CreatePlateGeometry": true,
    "PlateThickness": 20,
    "PlateMargin": 1
  },
  "Allowances": {
    "AdditionalTop": 0,
    "AdditionalBottom": 10
  }
}
```

Mode values are `SelectElements` (0), `Preselected` (1), `ByFilter` (2), `SelectLinkedElements` (3), and `IfcAndDwg` (4). Interactive selection modes wait for Revit selection input. Omit `UseFamily` and `Profile` to use the built-in section.

## IFC ceilings with DWG grids

Use **IFC ceilings and DWG grids** when the architectural ceiling geometry arrives as IFC and its grid is supplied separately as CAD linework, for example from Archicad.

1. Link the IFC and place/import the DWGs in Revit first. Select a loaded instance under **IFC ceiling link** and one or more instances under **Ceiling grid imports**. The DWG collector lists CAD imports and CAD links from Imported Categories in the active document, including view-specific imports. No file pickers are used.
2. Level mapping is automatic by default. Each DWG uses its Revit reference level, or its owner plan level for a view-specific import. The extension first matches the IFC storey name (case-insensitive), then tries the linked IFC level elevation in its placed position, within 1 mm. A single IFC storey needs no mapping. If no unique match exists, generation stops with an explanation; drawing filenames and nearest storeys are not guessed. Enable **Override level mapping** to show **DWG instance → IFC level** and override individual drawings. Keys may be the imported category name or instance UniqueId; use UniqueId for repeated drawings. The value dropdown collects the ceiling storeys from the selected IFC link; refresh it after changing links. It excludes template levels and storeys without ceilings. Entries retain the exact IFC storey names; drawings without an override continue to use automatic matching. Hidden manual entries are ignored when the override is off.
3. Select the ceiling grid layers in **Grid layers**. This multi-select collector lists layers from the selected DWG imports, with matching names shown once across drawings. Refresh the collector after changing the selected imports. It reads Imported Categories metadata without extracting drawing geometry. Leave the selection empty only for drawings containing grid linework alone, because empty includes all layers. Furniture, dimensions and other linework on included layers would also become profiles.
4. Choose the usual profile, plate and allowance settings, then run. Output is created in the active Revit model; the source files are not edited.

Align the placed IFC link and DWG imports in Revit. Their existing transforms and drawing units are respected; the extension does not realign them. DWG Z is ignored: each assigned grid is clipped to the placed IFC ceiling footprint, including openings, and projected onto its actual underside. This supports flat and planar sloped ceilings, rotated grids, uneven spacing and finite/staggered joints. Different storeys can use overlapping XY plans without mixing their grids.

The IFC must classify ceilings as **IfcCovering / CEILING**, either directly or through an IfcCoveringType, and associate them with a named building storey. Revit's IFC importer supplies the solid geometry; its resulting Revit category is not used to identify ceilings. Mesh-only geometry and curved undersides are not supported. This mode processes ceilings, not IFC floors. DWGs need model-space curves/polylines; hatch-only representations may need to be exported or exploded into linework first.

```json
{
  "Mode": "IfcAndDwg",
  "IfcLink": "<selected RevitLinkInstance.UniqueId>",
  "GridImports": ["<selected ImportInstance.UniqueId>"],
  "GridLevels": { "<selected ImportInstance.UniqueId>": "1. Etasje" },
  "IfcDwg": {
    "Layers": "CEILING-GRID;CEILING-JOINTS",
    "PanelJointGap": 0
  },
  "Plates": { "CreatePlateGeometry": true, "PlateThickness": 20, "PlateMargin": 1 },
  "Delete": true
}
```

Each run reads the already-loaded IFC link and selected import geometry. It creates no temporary IFC document, DWG imports or extraction views and never closes the linked document. A spatial index limits grid clipping to nearby lines. No persistent pattern cache is used. The run report lists drawing instances, assigned levels and segment counts. Reload changed source files in Revit before rerunning.

The IFC source path is resolved automatically from the selected link's conversion metadata. The original IFC must remain readable for ceiling classification, aggregate relationships and storey names; geometry comes from the loaded link. If metadata is missing or disagrees with loaded GlobalIds, generation stops before modifying output. IFC links must have been created with Revit's Link IFC workflow; an ordinary RVT link to an IFC conversion is not offered. The selectors and level mapping are root fields for compatibility with Assistant versions that cannot populate nested collections. Old unpublished file-based configurations require explicit instance selection; their paths are not silently imported or matched to arbitrary instances.

Output identity uses the **link instance UniqueId and ceiling GlobalId**. Repeated IFC link instances remain distinct. Unchanged profiles skip solid reconstruction; matched plates retain IDs and reuse shared types. Link movement/rotation changes world geometry while plate matching stays in source coordinates. Replacing the link instance or changing GlobalIds creates a different source identity. **Delete orphaned profiles** removes output for ceilings absent from the successfully read IFC associated with the selected instance. Unselected instances/storeys are preserved. Missing selections or an unloaded link stop before generation, and a failed ceiling retains its previous output. Earlier unpublished file-based output is not automatically reassigned to a link instance.

Only outermost IFC ceiling assemblies are processed: their component panels are already included in the linked assembly geometry. Coplanar pieces with equal thickness are combined before applying the DWG linework. Touching compound layers with equal footprints contribute one exposed underside. A drawing containing only the matching perimeter is supported for an undivided ceiling.

**IFC panel joint gap (mm)** defaults to **0**. For an IFC ceiling assembled from separate panels, set it to the modelled joint width (for example **2 mm**). This closes small gaps within the same coplanar assembly so DWG lines at the joint centres can divide the whole ceiling. Larger openings and different heights remain separate. The allowance is applied in plan; inspect sloped and irregular assemblies when using it.

Verified with the production **T-A-200-00-00-00** Archicad IFC and drawings for **1. etasje**, **2. etasje** and **3. etasje** in Revit 2026: **132 profile elements and 4,330 plate placeholders**, with no failed hosts. Used layers `266- Himling og innvendig overflate(Nye konstruksjoner)` and `256- Faste himlinger og overflatebehandling(Nye konstruksjoner)`, a 2 mm panel joint gap, 20 mm plate thickness and **1.5 mm plate margin**. At 1 mm margin, one plate retained a narrow sliver below Revit's solid tolerance; increasing the clearance resolved it. Takplan was omitted because the IFC has no ceilings assigned to that storey. An unchanged rerun retained all **4,462 output IDs** and changed no geometry.

Those original file-based tests required an IFC reference conversion taking several minutes. Diagnostic runs reused the converted reference document; generation took 44.21 s and the unchanged rerun 35.31 s, excluding conversion. They are historical measurements, not benchmarks for the new placed-source mode. Revit now owns IFC/DWG loading; generation reads the already-placed sources without caching their patterns.

The placed-source regression in Revit 2026 produced **132 profiles and 4,333 plates**. All **4,465 output IDs** survived both an unchanged rerun and a translation/rotation of the IFC link and DWG imports. Plate centers followed the placement transform. No temporary imports, documents or views were created, and missing selections preserved existing output. The small plate-count difference from the historical file workflow follows consistent grid rounding in IFC-local coordinates, which keeps small plate regions stable when sources move.

Additional verification uses a Revit 2026 export of the AKER fixture: eleven ceilings on two storeys, including rotated and sloped cases. Grid-only DWGs are exported from the actual native pattern segments; native reflected-ceiling-plan DWGs are also supplied for inspection. Tests cover matching heights and grid lengths, a 500 mm IFC height edit, a 25 mm DWG grid edit, unchanged reruns, ID retention, missing-file protection and orphan cleanup.

## Linked models and selection

Loaded, directly linked ceilings and floors are supported. Output is created in the active model; the linked RVT is never modified. Select linked elements picks individual ceilings/floors through Revit's linked-element picker. By filter includes every instance of each selected linked document. Nested links are not traversed.

Each output stores the link instance UniqueId and source host UniqueId, so repeated instances and matching numeric element IDs remain distinct. Movement and rotation regenerate profiles in place. Plate matching uses source-model coordinates so the same plate retains its ID when the link moves. Plate definitions remain shared across instances. Deleted links/hosts can be cleaned up with Delete orphaned profiles; unloaded links retain existing output. Linked geometry uses the active model's category material and creation phase rather than copying invalid material or phase IDs from another document.

Scripted filter example:

```json
{
  "Mode": "ByFilter",
  "Filter": {
    "Documents": ["Himling-baderomsflis test AKER"],
    "Categories": ["Ceilings", "Floors"]
  },
  "Plates": {
    "CreatePlateGeometry": true,
    "PlateThickness": 20
  }
}
```

Use the document name shown in Assistant's model picker. For the active model, the filter can use `"UseActiveDocument": true`. The filter is resolved by Assistant into per-document Revit collectors; it is not a list of destination-model element IDs.

## Supported geometry

- Ceiling bottom faces and floor top faces, including planar sloped faces.
- Foreground **model** patterns, including rotated, offset, staggered and dashed grids and instance-level alignment.
- Uneven spacing represented by multiple pattern grids: alternating row widths, different pitches and independent origins. Each rendered segment is followed; no common grid spacing is assumed.
- Interior openings, concave boundaries and curved perimeter curves on planar faces.
- Painted face materials and compound host thickness.

Drafting patterns, solid fills and missing foreground patterns are skipped. Curved/nonplanar host surfaces are not supported. Profiles must be one closed planar loop, with their origin on the family XY plane. Failed hosts retain their previous geometry and appear in the result message. A 100,000 exported-segment limit per host bounds unusually dense patterns.

## Regeneration and performance

Revit's native 2D exporter supplies the actual rendered pattern segments, including dash gaps and instance alignment. Faces are grouped before view creation, so compatible, nonoverlapping coplanar hosts in the same phase share one temporary view and its export passes. The crop covers every face in the batch, with depth based on the thickest host. Each export view isolates its source hosts (or the relevant link instance for linked hosts) so generated profiles and plates in the active document cannot obscure hatch segments. Linked extraction uses the rendered visibility within that link. Temporary views are rolled back. Pattern analysis runs fresh on every invocation; no pattern cache is used. Boundary tessellation and bounds are reused only within that invocation to avoid repeated work while grouping faces.

A persistent SHA-256 signature includes exported segments, face boundaries, orientation, thickness, material, evaluated profile curves, profile selection and clipping allowances. Unchanged hosts retain their DirectShape ID and skip solid construction and SetShape. Parameter-only changes are copied separately. Existing legacy profiles migrate in place, and duplicate records are cleaned up after successful regeneration.

Straight pattern segments use extrusions. Perimeters use sweeps; clipping respects openings. Interior strips avoid Boolean intersections when their cross-section fits safely within the face and thickness. Sloped surfaces use an orthonormal frame instead of flattening the pattern into world XY. At circular boundaries, orthogonal profile sections are split into exact rectangular bands before clipping. If Revit rejects a tangent strip intersection, planar circle clipping is used, with a maximum 0.01 mm chord approximation only when analytic short arcs cannot form a solid.

Unchanged runs still inspect the native pattern: instance grid changes do not reliably change a host boundary, so a boundary-only shortcut would miss edits.

Tight straight perimeter jogs that defeat a closed sweep fall back to individually clipped members with overlapping end joints. If Revit's Boolean kernel rejects a straight member with an orthogonal profile, planar footprint clipping constructs its section bands directly. Plate definitions are checked against DirectShape validation; 0.01 mm stair-step noise can be simplified within definition precision. Geometry that still cannot form a valid solid reports an error rather than silently dropping the plate. Adjust the plate margin if a source creates extremely narrow slivers.

Regenerated hosts also retain their existing DirectShape ElementId and UniqueId: geometry is replaced with SetShape, without deleting and recreating the element. New elements are created only for hosts without existing output.

## Build and verification

Project infrastructure follows the latest stable **Revit Automation Extension for Assistant** template (`cwrvtae`) from `CW.Assistant.Extensions.Templates` **26.6.1**, verified against NuGet on 25 October 2026. It uses the template's `26.*` Assistant Revit SDK references, typed field/collector attributes and .NET Framework annotation references. The extension registration ID is preserved; profile and plate inputs use the nested configuration shown above. Revit 2026 remains the default build target for this project.

Builds support Revit **2020–2027**. Native 2D pattern export requires Revit 2020 or later. Revit 2027 targets **.NET 10** and requires the .NET 10 SDK to build; Revit 2025/2026 target .NET 8. Debug defaults to Revit 2026. Revit 2019 requires the previous extension release.

### Develop in Assistant

1. Add a Revit Extension action in Assistant and choose **Develop**.
2. Select this repository's `CreateCeilingProfiles.csproj`.
3. Connect to Revit 2026 with a test model open.
4. After source changes, click **Reload** in the action's Configuration area to rebuild and load the extension. Publishing is not required for each change.
5. Review the build output, configure the action, and run it. Save the Assistant action to retain its settings.

For a command-line build, use `dotnet build CreateCeilingProfiles.csproj -c "Release 2026"`, or `-c "Release 2027"` for Revit 2027. Debug/Release 2027 configurations and the 2027 package are included in CI. The default development target remains 2026. Revit 2027 compilation and packaging are verified; live runtime verification is pending because the installed 2027 preview license has expired.

The [Assistant MCP integration harness](Tests/Integration/README.md) runs against working copies of the supplied AKER Revit 2026 fixture. Tests inspect actual Revit geometry and document changes, with test mutations rolled back.

Verified in Revit 2026:

- All ten supplied ceilings and six generated local floor fixtures, including signed clipping, default/custom profiles, grid edits, plate geometry and retained IDs.
- The original AKER RVT linked into a new destination model: **10 profile elements and 876 plates**, using the built-in profile, Top 0 mm, Bottom 10 mm and plate thickness 20 mm.
- Unchanged linked reruns, translation/rotation with transformed geometry checks, separate output for two instances of the same link, mirrored-instance regeneration, and cleanup after deleting one instance.
- The actual **Select linked elements** picker, plus filter-field visibility and model/category selection in Assistant's normal installed version.

The original RVT contains no floors, so linked-floor runtime fixtures were not exercised. Other Revit years require their own runtime verification. Recorded run times describe those test runs and are not a controlled performance comparison with the original extension.

## Troubleshooting

| Symptom | Check |
| :--- | :--- |
| Filter field is hidden | Set Selection mode to **By filter**. |
| No hosts selected | Select ceilings/floors, or configure the filter's models and categories. Selecting a link instance in Preselected mode does not select its contents. |
| Profile is missing from the dropdown | Load the profile family in the destination model and reload the action, or turn Use profile family off. A family loaded only in a linked model is not a destination profile choice. |
| Profile is clipped or a lower stem is missing | Review the section's local Y extents and the Top/Bottom allowances. The built-in lower stem needs 23 mm of outward allowance to be fully retained. |
| Existing plates remain after disabling Create plates | Disabling generation leaves them unchanged. Orphan cleanup applies only to deleted source hosts/links. |
| Linked pattern extraction fails | Confirm the link is loaded and its relevant surface pattern is rendered. Nested links are not traversed. Review the per-host error in the result. |
| Center lies outside an irregular plate | The alignment origin is the lower-face bounding-rectangle center, which can fall outside a concave or perforated outline. |

## Run report

Selected parameters are synchronized on each extension run, even when geometry is unchanged. Changing or clearing a ceiling/floor value updates its profile and plates when **Create plates** is enabled. Selected names, built-in IDs and shared-parameter GUIDs resolve on the host instance first, then its type. The parameter collector includes host type parameters. Destination lookup also checks the generated instance first, then its type. Output types are shared only when their copied type values match, so different ceiling types cannot overwrite each other; Select All Instances selects the resulting type group. Each host's values are read once for all its output; raw string, integer, double and same-document element-ID values are compared before writing. Equal values cause no parameter write. Document-local element references, including phases, are not copied across links. Missing, read-only or incompatible destination parameters are skipped. Parameters not selected for copying are left alone; same-document phases continue to follow the host. No automatic background updater is installed.

Each run returns native Assistant Markdown with separate profile and plate count tables, selected ceiling/floor counts, elapsed time and the settings used. Geometry that was unchanged is reported separately from copied parameter updates. Plate updates include geometry or parameter changes. Regenerated profiles retain their IDs. Errors list the affected host IDs; successful hosts remain committed and failed hosts retain their previous output. Cancellation reports that the run was rolled back. Skipped hosts have no supported model pattern and their obsolete managed output is removed. Plate counts appear when placement is enabled or orphan plates were deleted.
