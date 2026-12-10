# Contributing to RS2 Campaign Monitor

**English** | [日本語](CONTRIBUTING_ja.md)

This document describes the development and contribution guidelines for the Lilychic fork of RS2 Campaign Monitor.

These guidelines apply to this fork. Contributions submitted to the upstream project should follow the upstream project's requirements.

## Development principles

- Respect the upstream project's design, coding conventions and existing functionality.
- Keep changes focused on their intended purpose.
- Avoid unrelated refactoring, formatting changes and dependency upgrades.
- Prefer maintainable solutions over unnecessary architectural complexity.
- Preserve compatibility with supported environments unless a compatibility change is explicitly justified and documented.
- Keep confirmed facts, observations, assumptions and unverified hypotheses clearly separated.

The monitor is intended to remain read-only with respect to game campaign values. Experimental editing or repair functionality must be treated as a separate development scope.

## Development workflow

1. Start from an up-to-date and clean `main` branch.
2. Create a dedicated branch for the intended change.
3. Implement the change within its defined scope.
4. Update relevant tests and documentation.
5. Review the complete diff and remove unrelated changes.
6. Build and test the affected components.
7. Commit the reviewed changes with an appropriate commit message.
8. Push the development branch and open a pull request.
9. Merge after reviewing the changes and their validation results.

Suggested branch prefixes:

| Prefix | Purpose |
| --- | --- |
| `feature/` | New functionality |
| `fix/` | Bug fixes |
| `docs/` | Documentation |
| `refactor/` | Internal restructuring without intended behavior changes |
| `test/` | Test additions or improvements |
| `chore/` | Maintenance |

Pull requests should describe the purpose, scope, validation results and known limitations of the changes.

Prefer preserving meaningful commit history. Do not rewrite published history without a specific reason and explicit agreement.

## Coding conventions

Follow the existing style of the upstream codebase.

- Use English for source code identifiers.
- Use English as the primary language for source code comments. Bilingual English and Japanese comments are permitted, with English first.
- Bilingual comments are encouraged when explaining complex logic, design decisions, compatibility requirements or important limitations.
- Bilingual comments are optional and should not introduce unnecessary verbosity.
- Preserve existing upstream comments unless changes are necessary for accuracy or clarity.
- Preserve existing naming conventions and architectural boundaries.
- Keep formatting changes limited to the affected code.
- Avoid repository-wide formatting unless it is an explicitly defined maintenance task.
- Keep application behavior and documentation changes consistent.
- Do not introduce unrelated dependencies or framework upgrades.

Use `lower_snake_case` filenames for Lua modules maintained by this fork. Prefix project-specific modules with `rs2_`. Preserve framework-required filenames such as the UE4SS entry point `main.lua`.

Keep shared modules focused on their documented responsibilities. Avoid moving unrelated functionality into generic common modules.

Changes to coding conventions should be justified and committed separately from functional changes.

### C# application source layout

The WinUI 3 application builds from one project, `src/RS2Monitor/RS2Monitor.csproj`. Its directories group related code within the same assembly.

| Path | Responsibility |
| --- | --- |
| `Program.cs` | STA entry point, command-line parsing and WinUI dispatcher initialization |
| `App.xaml`, `App.xaml.cs` | Application resources, launch of the main window or UI-thread SelfTest, and exit status |
| `Application/` | Startup decisions, capture control, monitor data sources and display values |
| `Models/` | Capture snapshots and quest-event models |
| `Telemetry/` | Capture input, log headers and parsing |
| `Configuration/` | Local configuration and validation |
| `Data/` | Quest-event metadata catalog |
| `Diagnostics/` | Build identification |
| `UI/WinUI/` | Main window, Setup and Monitor views, refresh timer, always-on-top and window transparency |
| `Tests/` | Built-in SelfTest, including configuration, telemetry and WinUI view and lifecycle checks |

Keep the project file and runtime JSON data in the application directory. Put view-specific code in `UI/WinUI/` and reuse the application logic from both views and tests. Any future split into separate projects requires its own implementation and validation.

## Encoding and line endings

Use UTF-8 without a byte order mark (BOM) for text files unless a specific file format or tool requires otherwise.

Follow the repository's `.gitattributes` settings.

| File type | Working-tree line endings |
| --- | --- |
| `.cs`, `.csproj`, `.xaml` | LF |
| `.lua` | LF |
| `.md` | LF |
| `.json` | LF |
| `.ps1` | CRLF |
| `.cmd` | CRLF |
| Other files | Existing Git attributes and configuration |

Text files should normally end with a newline.

Do not change the repository's line-ending policy merely because the application runs on Windows.

Source file line endings and runtime data formats are separate concerns. Log parsing should retain compatibility with both LF and CRLF.

Use the repository's line ending normalization tool to check applicable working-tree files before committing:

```powershell
.\tools\repository\Normalize-LineEndings.ps1 -Check
```

The tool requires PowerShell 7 or later and follows explicit line ending rules in `.gitattributes`.

Review the preview before applying normalization. Resolve blocking conditions manually, and do not use normalization as a substitute for reviewing the complete diff.

See the [repository maintenance documentation](tools/repository/README.md) for usage, supported file formats and safety limitations.

## Development tools

Keep build and launch helpers under `scripts/` and development or maintenance tools under `tools/`.

Development tools maintained in the repository should:

- Keep machine-specific configuration separate from tracked source files.
- Avoid hard-coded local installation paths.
- Document their requirements, supported operations and known limitations.
- Prefer non-destructive previews and explicit application of changes where appropriate.
- Preserve unrelated files and provide appropriate recovery procedures.
- Be validated in an isolated environment before operations that modify a live development environment.

Use the [UE4SS development tools](tools/ue4ss/README.md) when managing a prepared UE4SS validation environment.

Review the synchronization plan before applying Mod changes. Close the game and monitor before applying synchronization or switching UE4SS versions.

Development tools are not runtime dependencies of the monitor and should not be included in ordinary binary release packages.

## Commit messages

Use the [Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/) format.

The commit subject should be concise and written in English.

The commit body should contain English and Japanese descriptions, in that order. Both descriptions should convey equivalent technical meaning.

Example:

```text
feat: add high-resolution capture timing

Preserve subsecond capture timestamps and display them in the
monitor without changing the existing capture interval settings.

Japanese:

秒未満のキャプチャ時刻を保持し、Monitorに表示する。
既存の取得間隔設定は変更しない。
```

Common commit types:

| Type | Purpose |
| --- | --- |
| `feat` | New functionality |
| `fix` | Bug fixes |
| `docs` | Documentation |
| `refactor` | Internal restructuring |
| `perf` | Performance improvements |
| `test` | Tests |
| `build` | Build system changes |
| `style` | Formatting-only changes |
| `chore` | Other maintenance |

For substantial changes, describe the motivation, implementation, validation results and known limitations where appropriate.

Keep unrelated changes in separate commits.

Automatically generated merge commit messages may retain their default format.

Use UTF-8 for commit messages.

Existing commits are not rewritten solely to adopt these guidelines.

## Documentation and language

Japanese is the primary working language for the maintainer of this fork.

Public project documentation should be maintained in both English and Japanese.

Use separate files for each language.

Use unsuffixed filenames for English documentation and an underscore followed by a language tag for translated documentation, such as `_ja.md` for Japanese.

Apply this convention to Markdown documentation. Localization resources and other framework-specific files should follow the conventions of their respective frameworks or tools.

| English | Japanese |
| --- | --- |
| `README.md` | `README_ja.md` |
| `CHANGELOG.md` | `CHANGELOG_ja.md` |
| `CONTRIBUTING.md` | `CONTRIBUTING_ja.md` |
| `docs/ROADMAP.md` | `docs/ROADMAP_ja.md` |
| `docs/research/TIME-SOURCE-INVESTIGATION.md` | `docs/research/TIME-SOURCE-INVESTIGATION_ja.md` |

Provide reciprocal language navigation links.

Maintain equivalent technical content in both languages. Update corresponding documents together when changing specifications, requirements, installation instructions or known limitations.

Development notes and investigation records may be written primarily in Japanese. Translate information needed for public documentation or upstream collaboration.

Keep original license texts and copyright notices intact.

## Testing and validation

Run the relevant automated tests before merging functional changes.

`scripts/Build.ps1` and `scripts/Run.ps1` officially support stable PowerShell 7.6 LTS and later. On Windows PowerShell 5.1, versions below 7.6, or prerelease versions, the scripts warn and continue. Compatibility with these shells is not guaranteed.

Run the product build from the repository root.

```powershell
pwsh -NoProfile -File .\scripts\Build.ps1
```

The script publishes the self-contained application to a staging directory and runs its `--self-test` there before switching `dist`. SelfTest runs on the WinUI thread and exercises real Setup and Monitor views with temporary test data.

Changes involving game behavior, UE4SS integration, Lua execution or performance may require additional in-game validation.

Select regression tests according to the scope and risk of the changes.

Use the latest supported UE4SS version as the primary live validation environment. For older supported versions, focus on compatibility-sensitive behavior and smoke tests unless the changes require broader validation.

Source comparisons, automated tests and archived-log tests may replace in-game tests where they provide sufficient evidence for the affected behavior.

Expand the validation scope when failures or unexpected differences are identified. Do not report omitted tests as passed.

When reporting validation results:

- Identify the tested application revision and relevant environment.
- Record what was actually tested.
- Distinguish automated tests, archived-log tests and live in-game tests.
- Clearly identify failed, incomplete and unperformed tests.
- Do not report a test as passed solely because the implementation appears correct.
- Document known limitations and unresolved issues.

Documentation-only changes should be reviewed for technical accuracy, translation consistency, valid links, encoding and line endings.

## AI-assisted development

AI-assisted development is permitted and is an established part of this project.

AI-generated code, documentation and analysis must be reviewed before acceptance.

The maintainer remains responsible for design decisions, scope, validation and integration.

AI-generated explanations are not a substitute for source inspection, automated tests or live observations.

Do not invent test results, source references, game mechanics or compatibility claims.

## Versioning and releases

Keep application version information, changelog entries and release tags consistent.

Use [Semantic Versioning 2.0.0](https://semver.org/) as the basis for application versioning, starting with version 1.1.0.

- MAJOR: incompatible changes to supported public interfaces or documented compatibility contracts.
- MINOR: backward-compatible functionality additions.
- PATCH: backward-compatible bug fixes.

Evaluate the impact on documented user-facing behavior, supported environments and data compatibility when selecting a version increment.

Development commits, documentation-only changes and internal refactoring do not automatically require a version increment.

Determine the next application version when preparing an intentionally selected development milestone. Update the application version and both language editions of the changelog before creating its release tag.

Use Git revision and working-tree state metadata to distinguish development builds from identified clean builds.

Preserve historical version identifiers and tags, including versions created before this policy was adopted.

Create release tags only for intentionally selected development milestones.

Prefer annotated Git tags for identified versions.

Use `lilychic/vMAJOR.MINOR.PATCH` for new stable version tags created by this fork. Preserve existing upstream and fork tags without renaming them.

A Git tag does not by itself constitute publication of a binary release.

Builds intended for distribution should be produced from an identified clean source revision.

Use a supported .NET runtime for new binary releases. Record the SDK version, target framework, runtime version and target architecture used for distribution builds.

Verify the build identity before distributing binaries.

Do not move or replace a published version tag without a specific reason and explicit agreement.

Documentation-only changes do not necessarily require an application version change.

## Distribution and repository hygiene

Do not commit personal configuration files, credentials, local paths, save data, raw game assets, extracted localization tables or object dumps.

Keep local investigation artifacts outside the repository unless their inclusion is explicitly justified, permitted and appropriate.

Respect the project's MIT license and the licenses of third-party components.

Preserve upstream attribution and existing copyright notices.

## Upstream contributions

Changes intended for the upstream project should be isolated from fork-specific branding, language policies and unrelated features.

Use English when communicating with the upstream project unless its maintainers request otherwise.

Follow upstream contribution requirements when submitting issues or pull requests.

The guidelines in this document are not intended to impose this fork's development policies on the upstream project.
