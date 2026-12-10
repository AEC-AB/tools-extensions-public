# Public Assistant Extensions
![Assistant by AEC Logo](./Assistant-by-AEC-full-logo.svg)
A shared, community-driven collection of Assistant extensions.

## What is Assistant by AEC?

Assistant is an extensible automation and orchestration platform for the AEC (Architecture, Engineering, and Construction) industry. It standardizes, automates, and operationalizes BIM- and model-based workflows across tools such as Revit, Tekla Structures, AutoCAD, Navisworks, Solibri, Dynamo, and related ecosystems. The core value is **standardization made executable**—turning approved ways of working into repeatable, auditable workflows that anyone can run.

Assistant workflows can run manually, scheduled, or event-based, and span multiple applications within a single flow.

Automation here is more than eliminating manual clicks. By encoding approved methods into executable steps, teams get consistent outcomes, higher quality, and less dependency on a handful of key people to remember how things should be done.


To learn more about Assistant, download the application, or start a free trial, visit **https://assistant.aec.se/**.

## How Assistant is put together

- Core platform: Loads and executes workflows, manages configuration and context, and orchestrates calls to integrations. It is tool-agnostic and not part of this repository.
- Integrations (host apps): Thin layers that know how to talk to applications such as Revit, Tekla Structures, AutoCAD, Navisworks, and others, exposing a consistent execution model to the core. They may run in-process or out-of-process depending on the host.
- Extensions (this repo): Small, focused units of functionality bound to a specific integration and tech stack. They trigger native commands, read/validate/modify model data, export files (IFC, DWG, reports), enforce standards, automate coordination tasks, or bridge data between tools. Assistant composes these into larger workflows.

## What lives in this repository

- Public, open-source extensions for Assistant—generic, reusable building blocks meant to be dropped into Assistant workflows.
- No company-specific or project-specific logic.
- Reference implementations that show how to build Assistant extensions for common AEC tools.

## Repository layout

Extensions follow a consistent convention:

```
Integration/
└── TechStack/
    └── Extension/
```


Each extension folder typically contains:
- Source code for the action/command.
- A minimal project file and build configuration for the target host.
- A README describing usage, inputs/outputs, and any host-specific notes.

Assistant itself is **not open source**; only the extensions are.

## Developer Documentation

**New to building extensions?** Start with the [Extension Development Docs](./docs/README.md). The landing page links to the guides from the latest published release.

## Who this repo is for

- Developers building Assistant extensions.
- Technical BIM specialists and automation engineers.
- Contributors who want to create reusable, shareable functionality for the Assistant platform.

## Contributing

Contributions are welcome. Please open an issue or pull request if you want to improve an existing extension or contribute a new generic extension. Keep contributions generic and reusable, avoid company- or project-specific logic, and follow the established folder and coding conventions.

Before contributing code, review the [development documentation](./docs/README.md).

## Signed builds

PCs with App Control for Business (WDAC) or Smart App Control block DLLs that are not signed. The [Sign extensions](./.github/workflows/sign-extensions.yml) workflow builds extensions on `main` and signs them with AEC's code-signing certificate in Azure Key Vault. It runs on pushes to `main` that change `src/` or `build/`, and you can start it manually with extension project names or `all`. It never runs for pull requests.

The workflow has two jobs. The `build` job has no credentials: it publishes each extension per host version the way the Assistant app does, zips each output as `{Project}.{HostVersion}.{Version}.zip`, and uploads the unsigned zips. The `sign` job checks out no code. It downloads the zips and signs every executable file that has no signature yet with a pinned version of `assistant-ext sign` from the `CW.Assistant.Extensions.Tool` package, then uploads the `signed-extensions` artifact. Files that are already signed, such as Microsoft's, keep their own signature.

To build the same unsigned zips locally, run:

```powershell
dotnet run --project build/ExtensionBuilder.csproj -- --target PackExtensions --extensions <ProjectName>
```

The zips go to `artifacts/extensions/<Integration>/`.

Do not merge the workflow to `main` before this setup exists:

- `ASSISTANT_EXT_VERSION` in the workflow file, set to a released version of `CW.Assistant.Extensions.Tool`.
- A GitHub environment named `signing` with **Deployment branches and tags** set to **Selected branches and tags**, `main` only. Add required reviewers if you want to approve each signing run.
- Repository or environment variables (not secrets): `AZURE_CLIENT_ID` and `AZURE_TENANT_ID` for the Azure identity the workflow signs in as, and `SIGNING_KEY_VAULT_URL` and `SIGNING_CERTIFICATE_NAME` for the key vault and certificate.
- On that identity, a federated credential with subject `repo:AEC-AB/tools-extensions-public:environment:signing`. It is safe only together with the branch rule on the environment.
- On the key vault, the *Key Vault Crypto User* and *Key Vault Certificate User* roles for that identity.
