# Coverage ledger

## Source commits at last run

| Repo | Branch | Commit | Run |
|---|---|---|---|
| tools-extensions-public | n/a (first run) | n/a | 20260925-214417 |

| Repo | Branch | Commit | Run |
|---|---|---|---|
| tools-extensions-public | main | be9cc40 | 20261009-163727 |

| Repo | Branch | Commit | Run |
|---|---|---|---|
| tools-extensions-public | main | ede81b9 | 20261214-181105 |

| Repo | Branch | Commit | Run |
|---|---|---|---|
| tools-extensions-public | main | 04821c0 | 20261114-121630 |

| Repo | Branch | Commit | Run |
|---|---|---|---|
| tools-extensions-public | main | b26816c | 20261218-192143 |

## Repo map

| Repo | Path | What it is | Entry points, config, pipelines |
|---|---|---|---|
| tools-extensions-public | `src/AutoCAD/dotnet/` | AutoCAD .NET extensions | LISPRunner.cs, RunCommand.cs (CLI entry points) |
| tools-extensions-public | `src/Navisworks/dotnet/` | Navisworks .NET extensions | StreamBIM* projects (StreamBIMUploader, StreamBIMDownloader), DaluxCloudUpload, DaluxCloudDownload (CLI extensions with FluentFTP/HttpClient) |
| tools-extensions-public | `src/Revit/dotnet/` | Revit .NET extensions | DWGExport, LoadFamily, NWCExport, PrintPDF, RevitExtensionDemo, ZoomToSelected (CLI extensions; PrintPDF has its own SimpleLogger, Telemetry) |
| tools-extensions-public | `src/Tekla/dotnet/` | Tekla .NET extensions | IFCExport, ReadIn, RefreshReferenceModels, SaveModel, SetSelectionFilter, WriteOut, ZoomToSelected |
| tools-extensions-public | `src/Assistant/dotnet/` | Assistant CLI framework + extensions | Assistant.csproj (shared framework), StreamBIM/ shared services, DaluxCloudUpload/Download, StreamBIMUploader/Downloader |
| tools-extensions-public | `build/` | Build system (dotnet CLI tool) | ExtensionBuilder.csproj, ExtensionBuilder.slnx, Build.Compile.cs, Build.ComputeChangedProjects.cs, Build.Final.cs, Build.cs |
| tools-extensions-public | `.github/workflows/` | CI/CD pipelines | build-dotnet-changed.yml, sync-extension-docs.yml, validate-extension-docs.yml |
| tools-extensions-public | `.github/scripts/` | CI/CD scripts | Sync-ExtensionDocs.ps1, Test-MarkdownLinks.ps1, tests/Test-Sync-ExtensionDocs.ps1 |
| tools-extensions-public | `nuget.config` | NuGet package source config (global) | n/a |
| tools-extensions-public | `src/Revit/dotnet/Directory.Build.props` | MSBuild props (shared Revit project config) | n/a |
| tools-extensions-public | `src/Revit/dotnet/Directory.Build.targets` | MSBuild targets (shared Revit build config) | n/a |
| tools-extensions-public | `src/Tekla/dotnet/Directory.Build.props` | MSBuild props (shared Tekla project config) | n/a |
| tools-extensions-public | `src/Tekla/dotnet/Directory.Build.targets` | MSBuild targets (shared Tekla build config) | n/a |
| tools-extensions-public | `src/Tekla/dotnet/*/nuget.config` | Per-project NuGet config (multiple Tekla projects) | n/a |

## Reviewed

| Category | Area | Run | Notes |
|---|---|---|---|
| Injection / RCE | LISPRunner command injection | 20260926-015629 | SEC-004: Both script-file and inline modes pass user content to AutoCAD via SendStringToExecute() with zero sanitization |
| Injection / RCE | RunCommand command injection | 20260926-015629 | SEC-005: User-supplied command strings passed directly to AutoCAD SendCommand() with no whitelist or validation |
| Injection / Path Traversal | DaluxCloudDownload path traversal | 20260926-015629 | SEC-006: Server-supplied RelativePath and FileName used in Path.Combine without traversal validation |
| CI/CD security | GitHub workflows and scripts | 20260926-015629 | Verified input validation, security scanning, and token scoping in sync-extension-docs.yml, validate-extension-docs.yml, and build-dotnet-changed.yml. Sync-ExtensionDocs.ps1 has path traversal protection for .nupkg entries and private content scanning. |
| Injection / Path Traversal | StreamBIM file path handling | 20260926-215844 | Reviewed StreamBimPathHelper.cs, autofill collectors, and file transfer services - path traversal protection in CreateLocalPath (bounds check), NormalizeRelativePath (rejects . and .. segments), and autofill input validation. No new finding. |
| Injection | StreamBIM autofill collectors | 20260926-215844 | All four autofill collectors validated - Uploader calls NormalizeRelativePath() which rejects . and .. segments; Downloader autofill is read-only FTP listing (no write risk); project root collector only lists FTP root. No new finding. |
| Config | NuGet.config security | 20260926-215844 | Reviewed root nuget.config and 7 Tekla per-project nuget.config files - all reference official NuGet source (api.nuget.org/v3), use <clear/> to prevent inheritance, no credentials or third-party sources. No finding. |
| Config | Directory.Build.props/targets | 20260926-215844 | Reviewed Revit and Tekla Directory.Build.props and .targets - no secrets, no insecure defaults, proper package isolation (PrivateAssets=all). Minor hygiene: CW.Assistant.Extensions packages use wildcard version 26.* (reproducibility concern). No finding. |
| Dependencies | .NET package versions | 20260926-215844 | SBOM reviewed - 7 NuGet packages. Microsoft.CSharp 4.7.0 is old (.NET Core 3.1 era). All others current. No CVE claims possible offline. Transitive deps not in SBOM. Dependencies.md updated with full detail. |
| Inconsistency | API version skew | 20260926-215844 | Reviewed DaluxApiService.cs in both upload and download projects - uses 5 API versions (1.0, 1.2, 5.0, 5.1, 5.2) consistently across both services. No cross-service version mismatch. Info: older versions (1.0, 1.2) could break silently if Dalux deprecates them. No new finding. |
| Inconsistency | Shared code in multiple projects | 20260926-215844 | StreamBim/ is a single shared library (CredentialProvider, FtpClientFactory, PathHelper, ExceptionHelper, Models/UserCredentials) referenced by both Uploader and Downloader via Compile Include. Both consumers use identical code. No inconsistency. Security logic is centralized and consistent. No new finding. |
| Data protection | Error message exposure | 20260926-215844 | SEC-007: HandleException<T> in DaluxApiService.cs lines 122-130 includes _baseUrl ("https://node1.field.dalux.com/service/api") in error messages returned to client. LOW severity information disclosure. Same code in DaluxCloudDownload version. Fix: remove _baseUrl from returned error text. |
| Inconsistency | nuget.config duplicates | 20260926-215844 | Reviewed 8 nuget.config files (1 root + 7 Tekla). All reference official NuGet source (api.nuget.org/v3) with <clear/> to prevent inheritance. SetSelectionFilter/nuget.config uses different whitespace/indentation but is semantically identical. No credential or third-party source differences. LOW hygiene: inconsistent formatting across 8 identical-semantic files. No new finding. |
| Injection | Revit extensions file operations | 20260926-215844 | Reviewed all five Revit Command.cs files (DWGExport, LoadFamily, NWCExport, PrintPDF, ZoomToSelected) plus ExportFileHelpers.cs and RevitExtensionDemoCommand.cs. File operations are UI-driven (file/folder picker), not user-typed. Output names are sanitized: DWGExport/NWCExport use `Regex.Replace(fileName, "[<>:"/\\|?*]", "_")`; PrintPDF uses `ExportFileHelpers.SanitizeFileName()` (replaces all invalid filename chars with `_`) and GUID-based temp files. No path traversal, command injection, or SQL injection vectors. All path operations are local file system, no remote calls. No new finding. |
| Injection / Path Traversal | Tekla IFCExport path traversal | 20260926-215844 | SEC-008: Output file path from XML config (deserialized via XmlSerializer) or SaveFileField override goes through Path.GetFullPath() with no traversal validation and automatic Directory.CreateDirectory(). Inconsistent with Revit DWGExport/NWCExport which sanitize filenames. Reviewed full IFCExport codebase: TeklaIFCExportCommand.cs, TeklaIFCExportArgs.cs, IFCExportConfig.cs, GlobalUsings.cs - all code paths traced. |
| Injection / Path Traversal | Tekla IFCExport path traversal (re-verify) | 20260926-215844 | Session 6: Re-reviewed all IFCExport files, confirmed SEC-008 finding is complete and accurate. Two converging input vectors traced (ExportConfigFilePath → File.ReadAllBytes → XmlSerializer → IFCExportConfig.OutputFile; FilePathOverride → exportConfig.OutputFile), user-editable XML content confirmed, Directory.CreateDirectory auto-creates parent dirs. No additional findings in IFCExport (XmlSerializer safe against XXE by default, BasePointName validated via GetBasePointByName before use). |
| Injection | Tekla SetSelectionFilter | 20260926-215844 | Reviewed SelectObjectFromSelectionFilterCommand.cs, SelectionFilterCollector.cs, SelectObjectFromSelectionFilterArgs.cs. FilterName validated for null/whitespace (line 19), then passed to Tekla SDK's GetObjectsByFilterName() API (line 32). No file system, subprocess, or shell operations. SelectionFilterCollector constrains input to valid Tekla filter names from model property file directories. No finding. |
| Injection / Path Traversal | Tekla five file operation extensions (ReadIn, RefreshReferenceModels, SaveModel, WriteOut, ZoomToSelected) | 20260926-215844 | SEC-009: All five extensions reviewed and confirmed safe - no user file path input, only SDK APIs and hardcoded macro string literals. Each extension has minimal Args (empty or boolean-only). ReadIn uses ModelHistory API, RefreshReferenceModels iterates ReferenceModel objects, SaveModel calls ModelHandler.Save(), WriteOut uses hardcoded macro callback, ZoomToSelected uses drawing UI APIs. No new finding. |
| Injection / Path Traversal | Tekla macro builder helper string safety | 20260926-215844 | Reviewed ReadIn (TeklaReadInCommand.cs:27) and WriteOut (TeklaWriteOutCommand.cs:10) — TeklaMacroBuilderHelper.Callback() called with fully hardcoded literals only ("acmdRunPluginMethod", "SharingToolsFeature;Tool.SharingAutomation;r0.00:00:00"/"w", "main_frame"). ReadIn Args has only boolean fields (Save, FailTask); WriteOut Args has no fields. Other three Tekla extensions (RefreshReferenceModels, SaveModel, ZoomToSelected) do not use the macro builder. CW.Assistant.Extensions.Tekla.Helpers is an external NuGet package (not auditable source), but no user-controlled data reaches it from this repo's code. No finding. |
| Inconsistency | Tekla extension result pattern variance | 20260926-215844 | Reviewed all five Command.cs files (ReadIn, RefreshReferenceModels, SaveModel, WriteOut, ZoomToSelected). Variance exists but no security impact: ReadIn and RefreshReferenceModels use Result.Text with descriptive messages; SaveModel always returns Succeeded regardless of ModelHandler.Save() bool return (message text differs); WriteOut always returns Result.Empty.Succeeded(); ZoomToSelected always returns Succeeded with no error handling on Show()/Hide(). These are local model operations only — no security boundary crossed. No new finding. |
| Data protection / Path Traversal | Navisworks SaveDocumentAs path traversal and file path info disclosure | 20260926-215844 | SEC-010: SaveDocumentCommand.cs calls Directory.CreateDirectory() on unvalidated path from SaveFileField (line 11); OpenDocument and SaveDocumentAs echo full file paths in success messages (lines 26, 15); ClashDetectiveRunner logs full exception details to Trace (lines 39, 77, 84). Medium for directory creation abuse, LOW for information disclosure. |
| Logging | StreamBIM diagnostics logging | 20260926-215844 | SEC-011: StreamBimUploadDiagnostics.cs writes full file paths, FTP operation details, and raw exception messages to a temp directory log file. Opt-in via VerboseDiagnostics flag. No credentials in logs. Reviewed all call sites in StreamBimUploadService.cs and StreamBimFileTransferService.cs. |
| Auth/Config | FluentFTP security | 20260926-215844 | Well-configured: FtpEncryptionMode.Explicit with TLS 1.2 only, single factory, no override. No new finding. |
| Config | GitHub workflow secrets access | 20260926-215844 | Least-privilege GitHub App token scoped to tools-extensions-public, no secret exposure. No new finding. |
| Config | Build pipeline permissions | 20260926-215844 | Safe PR triggers (GitHub restricts fork secrets), no sensitive ops. No new finding. |
| Logging | PrintPDF telemetry/logging | 20260926-215844 | In-memory only, returned to Revit UI dialog, no PII or secrets. No new finding. |
| Re-verification | Tekla build config changes at be9cc40 | 20261009-163727 | SEC-008 (IFCExport path traversal) and SEC-009 (five Tekla extensions safe) re-verified. Commit only changes build config (.csproj, Directory.Build.props) to add Tekla 2025 support - no source code (.cs) modifications. Both findings confirmed still valid. |
| Personal data | DaluxUser personal data access path | 20261030-034207 | SEC-012: DaluxUser model has Email, FirstName, LastName. GetProjectUsersAsync is not called from anywhere in the codebase. CLI extension only, no web API serving this data. SEC-002 related finding already covers Dalux API key handling. |
| Incremental review | AssistantDemoExtension AllowedValues fix | 20261114-121630 | Commit 0f3f47d changed AssistantDemoExtensionArgs.cs line 163 from nameof() strings to enum values - bug fix, no security impact. README.md updated to match. No existing findings reference AssistantDemoExtension; no new findings created. |
| Incremental review | Commits cf4ec53, f330cea, 42c7897: publish extension docs 26.12.0 | 20261217-202619 | 32 files changed — all documentation (docs/dotnet/*.md: AGENT, APP_EXTENSION_DEVELOPER_GUIDE, ARGS_DEVELOPER_GUIDE, ASSISTANT_MCP, COOKBOOK, EXTENSION_TEMPLATES, PLATFORM_GUIDES/*, QUICK_START, REFERENCE, WRITING_EXTENSION_README_HELP_FILES, python/*), .gitattributes (LF normalization), and docs/README.md (published notice + navigation). No source code (.cs, .csproj, .config) modified. All 12 existing findings re-verified against commit cf4ec53 — evidence unchanged. No new findings in documentation (purely developer-facing guides; example URLs use api.example.com, no real credentials or secrets in docs). AssistantDemoExtension README.md: branding "Assistant by AEC" → "Assistant" cosmetic change. No new backlog items. |
| Incremental review | Commit 459b69c changes: build ComputeChangedProjects, autofill Get→GetAsync, branding rename | 20261214-181105 | Build script: Added PR merge commit handling, build-wide change detection, Directory.Build.targets support - all build-time logic, no user input, no secret handling. Autofill collectors: interface method Get renamed to GetAsync to match updated IAsyncAutoFillCollector, removed unused import. README.md: branding "Assistant by AEC" → "Assistant" only. Logo: SVG removed, PNG added. No security issues introduced. No existing findings affected. All existing Open findings remain valid. |
| Personal data | Who can read, export or log it | 20261214-181105 | Re-verified SEC-012: DaluxUser model has Email, FirstName, LastName; GetProjectUsersAsync defined but not called from anywhere (grep confirmed zero callers). No export, mail, log, or web API routes expose this data. CLI extension only. Commits 459b69c and ede81b9 touched only build scripts, method renames, and branding — no code path modified. Finding remains valid. |

| Incremental review | Commit b26816c: Add SECURITY.md with how to report security problems | 20261218-192143 | SECURITY.md added (9 lines, 1 file changed). Policy: report security issues by email to support@aec.se, not in public issues. Standard security contact file. No code, no secrets, no vulnerability. No existing findings (SEC-001 through SEC-012) reference SECURITY.md. No new findings. |
| Incremental review | Commit b26816c: security facts re-verification | 20261218-192143 | SECURITY.md is documentation-only. No source code (.cs, .csproj, .config) modified. All 12 existing Open findings confirmed still valid — no evidence changed in changed files. No new attack surfaces. |

## Backlog

Empty — all tracked areas reviewed.
