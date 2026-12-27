# OTS Dependencies

![The OTS tools of the Toolchain that build, test, and document CanvasPilot](ToolchainView.svg)

This document provides the integration and usage design for all Off-The-Shelf (OTS) software items used by CanvasPilot.
The per-item files under `docs/design/ots/` (runtime OTS) and `docs/design/ots/tools/` (OTS tools) cover the specifics
of each individual OTS item. The runtime OTS items are parts of the system in the Software Structure diagram; the OTS
tools never ship and are the parts of the `Toolchain` drawn above. The OTS items are:

- **Runtime libraries** that are part of the delivered application: Avalonia (user interface framework), AvaloniaEdit
  (text editing control of the message composer), CommunityToolkit.Mvvm (view model source generators), CanvasNet (draws
  image source files), HelpCards (the help cards of the drawing assistant), DocDown (reads PDF and Office documents for
  the copilot), and Speech (audio devices, speech models, and speech recognition); and the libraries of the AI copilot:
  AgentKit (confined tools and agent factories), Microsoft.Copilot.SDK (client of the Copilot CLI, which AgentKit drives
  on the Copilot CLI that the user installed; no Copilot runtime is bundled), the Microsoft Agent Framework (agents,
  sessions, and streamed turns), Microsoft.Extensions.AI (tools, messages, pictures, and chat clients),
  Microsoft.Extensions.Logging (the logger interface through which the Copilot runtime writes its log), and OllamaSharp
  (client of the Ollama server).
- **Packaging**: WiX Toolset, which builds the Windows installer package and puts its close-application custom action
  into the package.
- **OTS tools** (`docs/sysml2/model/tools.sysml`): xUnit, which runs the unit, user interface, and OTS tests; the lint
  tools LintMark, TextLint, and YamlLint; and the compliance, documentation, and analysis tools BuildMark, the CanvasNet
  tool (draws and compares the README banner), FileAssert, PrintMark, ReqStream, ReviewMark, SarifMark, SbomMark,
  SonarMark, SonarScanner, SysML2Tools, and VersionMark.

## Selection Criteria

OTS items are selected only when they satisfy the project's compliance and maintenance needs:

- The license shall be compatible with the project's MIT license and with redistribution of the
  built application.
- The item shall be actively maintained, with an established release history and a user community
  that reports and resolves defects.
- The item shall have an acceptable security track record, and vulnerabilities shall be
  addressed by the maintainers in a timely manner.
- Preference is given to items that provide qualification evidence of their own, such as a vendor
  self-validation suite that produces test results the build can consume, or that can be exercised
  through a small set of integration tests that call them the way the application does.

## Version Management Policy

OTS versions are pinned and upgraded deliberately. Dotnet tools are pinned in the tool manifest
(`.config/dotnet-tools.json`) and NuGet package references are pinned in the project files, so that
every build restores the same versions. Upgrades are initiated by Dependabot pull requests or by a
maintainer reviewing a new release. A major version change, or a change in the behavior of an
integration point described in the per-item design files, triggers a review of the affected design
and verification documents before the upgrade is accepted. Specific version numbers are not recorded
in design documentation; the tool versions used by each build are captured by VersionMark and
published in the build notes.

## General Integration Approach

Build, documentation, and quality tooling is consumed as dotnet tools restored from the tool manifest and invoked as
single, stateless process calls from the CI pipeline and from the local `build.ps1`, `fix.ps1`, and `lint.ps1` scripts.
The unit-testing framework (xUnit) is consumed directly as a package reference by the test projects. Cross-cutting
conventions are applied consistently: a non-zero exit code from any OTS tool fails the build, and generated outputs are
written to `generated/` folders or the `artifacts/` folder and are never committed. Runtime libraries, such as Avalonia,
AvaloniaEdit, CommunityToolkit.Mvvm, CanvasNet, HelpCards, DocDown, Speech, and the AI libraries, are NuGet package
references of the application; they are called in process from the unit or units that use them, and the seams described
in the subsystem designs keep the rest of the application and its tests independent of them. The WiX Toolset is consumed
as an MSBuild SDK by an installer project that is built only by the Windows build job.

## Qualification Strategy

OTS items are qualified by the strongest evidence each one can supply, together with pipeline output assertions. Tools
that have a self-validation suite are run by the pipeline, and the results are recorded as test evidence linked to the
item's OTS requirements. SonarScanner has no self-validation, so a FileAssert assertion on the report-task file it
writes confirms that it submitted the analysis. For documents produced by OTS tools, FileAssert assertions confirm that
the expected outputs exist and have the expected content. Runtime libraries without a self-validation mode (Avalonia,
AvaloniaEdit, CommunityToolkit.Mvvm, CanvasNet, HelpCards, DocDown, Speech, AgentKit, Microsoft.Copilot.SDK, the
Microsoft Agent Framework, Microsoft.Extensions.AI, Microsoft.Extensions.Logging, and OllamaSharp) are qualified by
tests in `test/OtsSoftwareTests` that call the library the way the application does, without a language model, a Copilot
CLI, or an Ollama server, and the WiX Toolset is qualified by a FileAssert assertion on the package it builds. The
Copilot runtime that the Copilot SDK would otherwise bundle is kept out by the `CopilotSkipCliDownload` property of
`Directory.Build.props`, and FileAssert assertions on the published output, together with a check of the installer's
file table, prove its absence. Before a version upgrade is accepted, the vendor's release notes are reviewed and the
self-validation, OTS test, and FileAssert evidence is regenerated by the pipeline and confirmed to pass.

## Scope

OTS items are third-party tools and libraries consumed by the project. This document covers the
integration pattern and usage design for each item. The internal design of OTS items is out of
scope; only how this project integrates and uses each item is documented.

Third-party material that is copied into the repository and is not restored by the build is not an OTS item and has no
integration design of its own: the Fluent System Icons glyphs (MIT License) that the `ThemeResources` unit vendors as
line icons are described in the design of that unit, listed in the About dialog, and delivered with the installed
application together with their license notice in `THIRD-PARTY-NOTICES.md`.

## OTS Items

The following runtime OTS items have integration design documentation under `docs/design/ots/`:

- Agent Framework (*agent-framework.md*) — runtime agents, sessions, and streamed turns of the AI copilot
- AgentKit (*agentkit.md*) — runtime confined tool framework and agent factories of the AI copilot
- Avalonia (*avalonia.md*) — runtime user interface framework
- AvaloniaEdit (*avalonia-edit.md*) — runtime text editing control of the message composer
- CanvasNet (*canvasnet.md*) — runtime library that draws image source files
- CommunityToolkit.Mvvm (*communitytoolkit-mvvm.md*) — runtime view model source generators
- Copilot SDK (*copilot-sdk.md*) — runtime client of the GitHub Copilot CLI, driven by AgentKit on the installed CLI
- DocDown (*docdown.md*) — runtime libraries that read PDF and Office documents for the copilot
- Extensions AI (*extensions-ai.md*) — runtime tools, messages, pictures, and chat clients of the AI copilot
- Extensions Logging (*extensions-logging.md*) — runtime logger interface through which the Copilot runtime writes its
  log
- HelpCards (*helpcards.md*) — runtime library of the help cards of the drawing assistant
- OllamaSharp (*ollamasharp.md*) — runtime client of the Ollama server
- Speech (*speech.md*) — runtime library for audio devices, speech models, speech recognition, and the native speech
  runtime
- WiX Toolset (*wix.md*) — Windows installer package build tool and its close-application custom action

The following OTS tools have integration design documentation under `docs/design/ots/tools/`:

- BuildMark (*buildmark.md*) — build-notes documentation tool
- CanvasNet tool (*canvasnet.md*) — draws the README banner and compares it with the committed image
- FileAssert (*fileassert.md*) — document and package assertion tool
- LintMark (*lintmark.md*) — Markdown lint and auto-fix tool
- PrintMark (*printmark.md*) — Markdown-to-PDF document compiler
- ReqStream (*reqstream.md*) — requirements traceability tool
- ReviewMark (*reviewmark.md*) — file review enforcement tool
- SarifMark (*sarifmark.md*) — SARIF report conversion tool
- SbomMark (*sbommark.md*) — installer SBOM generation and checking tool
- SonarMark (*sonarmark.md*) — SonarCloud quality report tool
- SonarScanner (*sonarscanner.md*) — SonarCloud static analysis scanner
- SysML2Tools (*sysml2tools.md*) — architecture model validation and diagram rendering tool
- TextLint (*textlint.md*) — spell-checking tool
- VersionMark (*versionmark.md*) — tool-version documentation tool
- xUnit (*xunit.md*) — unit-testing framework
- YamlLint (*yamllint.md*) — YAML lint and auto-fix tool

## References

N/A
