# OTS Verification

This section provides verification evidence for all Off-The-Shelf (OTS) software items used by CanvasPilot. The runtime
OTS items are the libraries Avalonia, AvaloniaEdit, CommunityToolkit.Mvvm, CanvasNet, HelpCards, DocDown, and Speech;
the AI copilot libraries AgentKit, Microsoft.Copilot.SDK, the Microsoft Agent Framework, Microsoft.Extensions.AI,
Microsoft.Extensions.Logging, and OllamaSharp; and the WiX Toolset that builds the installer package. The OTS tools,
which never ship, are the xUnit test framework; the lint tools LintMark, TextLint, and YamlLint; and the build,
documentation, and analysis tools BuildMark, the CanvasNet tool, FileAssert, PrintMark, ReqStream, ReviewMark,
SarifMark, SbomMark, SonarMark, SonarScanner, SysML2Tools, and VersionMark. The per-item files under
`docs/verification/ots/` (runtime OTS) and `docs/verification/ots/tools/` (OTS tools) cover the verification evidence
for each individual OTS item.

## Verification Strategy

Each OTS item is verified by the strongest evidence it can supply: the vendor's self-validation report where the tool
has one, integration tests that call a runtime library the way the application does, and pipeline output assertions
that exercise the specific features this project uses. A successful CI run, in which every OTS tool produces its
expected outputs and the downstream steps consume them, is itself evidence that each tool performs its required
function.

## Qualification Evidence

The evidence collected for each OTS item is the TRX test results produced by the tool's self-validation suite or by
the OTS tests in `test/OtsSoftwareTests`, and the FileAssert results for the documents and packages the build
generates. These results are linked to the OTS requirements in `docs/reqstream/ots/` and `docs/reqstream/ots/tools/`
and reported in the trace matrix,
so every feature listed in an item's integration design is covered by named test evidence.

## Regression Approach

When an OTS version is upgraded, the pipeline reruns every self-validation suite, OTS test, and FileAssert assertion
against the new version. The vendor's release notes are reviewed, and any integration point affected by a change is
re-qualified before the upgrade is merged. A failing self-validation test, OTS test, or assertion blocks the upgrade.

## Scope

Each OTS item is verified by a combination of:

- The OTS tool's own self-validation suite (for the tools that provide one)
- For SonarScanner, which has none, a FileAssert assertion that it wrote the report-task file of the analysis it
  submitted
- Pipeline output assertions performed by FileAssert on documents and packages produced by the item
- For runtime libraries without a self-validation mode, integration tests in `test/OtsSoftwareTests` that call
  the library the way the application does

Internal OTS design is out of scope; only integration and usage evidence is documented.

Third-party material that is copied into the repository and is not restored by the build (the vendored Fluent System
Icons glyphs of the user interface) is not an OTS item. Its evidence is the check that the published folder and the
installer carry its license notice (`THIRD-PARTY-NOTICES.md`), which the verification of the `ThemeResources` unit and
the system verification describe.

## OTS Items

The following runtime OTS items have verification evidence under `docs/verification/ots/`:

- Agent Framework (*agent-framework.md*) — runtime agents, sessions, and streamed turns of the AI copilot
- AgentKit (*agentkit.md*) — runtime confined tool framework and agent factories of the AI copilot
- Avalonia (*avalonia.md*) — runtime user interface framework
- AvaloniaEdit (*avalonia-edit.md*) — runtime text editing control of the message composer
- CanvasNet (*canvasnet.md*) — runtime library that draws image source files
- CommunityToolkit.Mvvm (*communitytoolkit-mvvm.md*) — runtime view model source generators
- Copilot SDK (*copilot-sdk.md*) — runtime client of the GitHub Copilot CLI, driven by AgentKit and not started in this
  version
- DocDown (*docdown.md*) — runtime libraries that read PDF and Office documents for the copilot
- Extensions AI (*extensions-ai.md*) — runtime tools, messages, pictures, and chat clients of the AI copilot
- Extensions Logging (*extensions-logging.md*) — runtime logger interface through which the Copilot runtime writes its
  log
- HelpCards (*helpcards.md*) — runtime library of the help cards of the drawing assistant
- OllamaSharp (*ollamasharp.md*) — runtime client of the Ollama server
- Speech (*speech.md*) — runtime library for audio devices, speech models, speech recognition, and the native speech
  runtime
- WiX Toolset (*wix.md*) — Windows installer package build tool and its close-application custom action

The following OTS tools have verification evidence under `docs/verification/ots/tools/`:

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
