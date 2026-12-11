# Development and verification

This is a pure C# Assistant extension. Prerequisites are .NET SDK 10 and the repository's NuGet access. It requires no setup scripts or separate runtime installation.

## Shared build settings

The project imports the integration's existing `Directory.Build.props` and `Directory.Build.targets`. Target framework, platform, language version, Assistant SDK version and assembly naming remain owned by those shared files. Explicit SDK imports let Assistant MCP discover the shared references and ensure shared assembly naming is applied before the SDK calculates project-reference paths. No shared settings are copied into a local `Configurations.targets` file and no shared file is changed.

From the repository root:

```powershell
dotnet build src/Assistant/dotnet/IdsValidator/IdsValidator.csproj --configuration Release
dotnet publish src/Assistant/dotnet/IdsValidator/IdsValidator.csproj --configuration Release --output artifacts/IdsValidator
```

The published folder contains the C# extension and its NuGet dependency assemblies. Generated output, private `.extension` registration metadata and test downloads are ignored by Git.

## Tests

### Automatic unit tests

```powershell
dotnet test tests/IdsValidator.UnitTests/IdsValidator.UnitTests.csproj --configuration Release
```

The xUnit suite uses small IFC and IDS fixtures authored in C#. It tests the production validation service, managed engine and report writers without downloading the buildingSMART corpus. Coverage includes pass/fail outcomes, actual/expected evidence, version selection, cardinalities, invalid and missing inputs, cancellation, source integrity, Markdown/JSON/HTML output and BCF element links. These tests need the .NET SDK and restored NuGet dependencies; they need no archive, external process or model data download.

`.github/workflows/validate-ids-validator.yml` runs these tests for relevant pull requests, verifies extension publishing and uploads TRX results. It never invokes the conformance runner.

### On-demand buildingSMART conformance

Run the **IDS buildingSMART conformance (on demand)** workflow manually in GitHub Actions, selecting the desired branch. It has only a `workflow_dispatch` trigger, so pull requests and pushes do not start it. Before the workflow is merged into the default branch, use the local command below.

```powershell
dotnet run --configuration Release --project tests/IdsValidator/IdsValidator.Conformance.csproj -- tests/IdsValidator/.cache/cases tests/IdsValidator/artifacts
```

The C# runner downloads the official buildingSMART corpus at commit `870f9c4e6e8f414e737b4d84ca1aa9b46fc6c8f3`, verifies archive SHA-256 `6035F80D1C40104AC7AEC8896954D40BFDA0A2F22A75CBF12A95283E7C2AB8B8`, and validates all 334 paired cases. Only IFC/IDS data is extracted; no code from the ZIP is executed. It also generates integration regressions for version selection, malformed XML, schema input instead of IDS, missing files, malformed IFC, IFC4X3, material properties and IFC2X3 mappings. No source project IFC/IDS files are included or altered.

The runner calls the production `ValidationService`, managed engine, report writer and BCF writer. It checks expected statuses, selected diagnostics, input hashes and BCF schema/reference integrity. Results are written to `test-results.json` with per-case JSON, HTML, Markdown and BCF reports. `.github/workflows/validate-ids-conformance.yml` runs this suite only on demand and uploads its machine-readable result.

Assistant MCP is also used to build and run the production command, including a valid model, three known violations, invalid IDS and missing files. The PR evidence records those command statuses independently of the console tests. There is no production test-suite UI.

## Standards boundaries

Original IDS bytes are audited with buildingSMART ids-lib before xBim reads them. `xsi:schemaLocation` selects supported IDS 1.0; author revision metadata does not select a schema. Explicit draft, future or ambiguous versions fail without conversion. Missing declarations are audited as IDS 1.0 with a warning.

xBim runs with full entity evidence, exact entity types, derived attributes disabled, schema migration disabled, strict auditing, no specification filter, no runtime tokens and no entity exclusions. IFC files open in read-only, in-memory mode. Incompatible IFC-version metadata is reported without skipping specifications. Cancellation is checked after upstream calls because upstream may convert cancellation into a result.

Overall technical errors take precedence over requirement failures and successes. Every specification, entity and message is inspected rather than trusting only the upstream overall status. Empty optional specifications pass; empty required specifications produce explicit cardinality findings. Multiple messages are grouped by their original facet reference, retaining stable requirement ordinals. Original facet XML preserves complete expected restrictions, while native typed observations and related entity identities preserve actual evidence. BCF links always identify the tested entity, rather than a property mentioned in a diagnostic.

## Scoped xBim conformance corrections

`StandardFacetBinders.cs` extends xBim 1.0.187 using its supported binder registration and protected constraint/datatype helpers. Source base: commit `e370372b19deef3bedfca5f20f2d1f9056cab274`, AGPL-3.0-only, copyright xbim Ltd and contributors.

- IFC2X3 entity requirements use the same schema occurrence/type mapping already used by upstream applicability. Native predefined-type checks remain intact; other schemas use native validation.
- Property facets use the same authoritative simple-property validation for objects, types, materials and profiles. Candidate selection validates normalized values before filtering, including when the property facet is first. Every matching property set must satisfy the requirement, including `.*` patterns. Ordinary occurrence overrides remain ahead of type properties. Quantity and predefined property sets retain native checks, scoped to each matching set; their messages retain the original rule reference.
- Material filters narrow heterogeneous property/attribute streams to object definitions before delegating to native xBim material filtering. Combined applicability retains matching objects in IFC2X3 and IFC4, including optional specifications.
- Classification filters also preserve object-definition typing after property/attribute filters. Part-of filtering uses native parent validation for each candidate, preserving ancestry semantics instead of the upstream filter's child-type check. Registered-binder tests cover both selector orders, entity-first filtering and matching/nonmatching relationships.
- Effective quantity datatype checks deduplicate by quantity name in occurrence-first order before projecting values. Overridden type quantities cannot invalidate occurrence quantities; other matching quantities remain checked.
- A prohibited property must not exist, including null or empty values, for ordinary objects/types as well as resources. Optional null-property behavior is unchanged.
- Property observations retain their explicit units, including enumeration units and each table axis. `PropertyUnits.cs` converts explicit SI, conversion-based and derived units to IDS SI values. Without an override, it resolves the matching named or derived project unit using the IDS measure/unit mapping. Validation, applicability and evidence use the same normalized observations.
- Bounded simple-value checks use inclusive interval containment with optional lower/upper endpoints. A setpoint cannot substitute for missing bounds or admit a value outside the interval. Min/max restrictions continue to check all observations and require every constrained endpoint. Lists and enumerations retain any-match behavior for simple values.
- IFC2X3 attribute-only applicability uses native attribute checks over actual model entities, avoiding upstream class discovery that includes types absent from IFC2X3. Attribute filters after resource-property selections also retain native checking semantics.

The initial corrections address four official expected-pass cases that failed in the unmodified engine. Additional regressions check incorrect values, datatypes, mapped classes, combined applicability, empty prohibited properties, unit precedence, all-value ranges, simple-value controls and inheritance. No test case names or project identifiers occur in production logic. Conformance evidence is not buildingSMART certification.

The pinned upstream `ValidationContext<T>` initializes a process-wide expression cache using an unsynchronized dictionary. Every production `EngineSession` now enters a shared asynchronous gate before opening the model and invoking xBim. Waiting is cancellation-aware, and cancellation or exceptions release only an acquired permit. The test suite launches concurrent sessions in a fresh C# test process to exercise cold-cache initialization, and verifies queued cancellation, gate recovery and continued validation. Unit test classes using direct binder APIs still share the `xBim validation` collection.

Resource collection checks evaluate positive value matches before applying prohibition to the collection. Unit tests exercise both mixed-value orders for materials and profiles directly through the binder, plus datatype checks through the production service. The strict IDS auditor rejects prohibited property value constraints before engine execution; separate tests retain this boundary. BCF verification snapshots violations once and checks component GlobalIds against a set.

### Known upstream conformance inconsistency

The [buildingSMART property-facet manual](https://github.com/buildingSMART/IDS/blob/870f9c4e6e8f414e737b4d84ca1aa9b46fc6c8f3/Documentation/UserManual/property-facet.md#supported-types-of-properties) specifies that a simple value inside a bounded interval passes. The pinned corpus fixture [fail-any_matching_value_in_a_bounded_property_will_pass_4_4](https://github.com/buildingSMART/IDS/blob/870f9c4e6e8f414e737b4d84ca1aa9b46fc6c8f3/Documentation/ImplementersDocumentation/TestCases/property/fail-any_matching_value_in_a_bounded_property_will_pass_4_4.ids) instead expects failure for 2 metres inside a 1–5 metre interval. The validator follows the documented interval rule. The unchanged conformance runner therefore reports this one mismatch and exits nonzero. It does not skip, relabel or alter the fixture. All other 333 official cases and all 26 supplemental cases match. Resolving this inconsistency requires an upstream corpus correction or standards clarification.
