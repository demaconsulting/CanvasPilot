## SbomMark Verification

This document provides the verification evidence for the SbomMark OTS tool. Requirements for this OTS tool are defined
in the SbomMark OTS Software Requirements document.

### Required Functionality

SbomMark writes a CycloneDX 1.6 and an SPDX 2.3 SBOM of the Windows installer when the installer project is built, its
`sbommark` command checks the SBOMs against a conformance profile, and it writes the dependency report, including the
build-time components, for the Build Notes.

### Verification Approach

SbomMark is verified by three complementary layers of evidence. First, every CI build job runs
`dotnet sbommark --validate --results artifacts/sbommark-self-validation-{os}.trx`, exercising SbomMark's built-in
self-validation suite and recording the results for ReqStream.

Second, after the installer is built, the Windows build job runs `dotnet sbommark check <sbom> --profile ntia-2021` for
the CycloneDX and the SPDX SBOM that the build wrote next to the MSI. The command exits with an error on any finding, so
an SBOM that lacks an NTIA 2021 minimum element fails the build. An informational step also runs
`dotnet sbommark check <sbom> --profile bsi-tr-03183-2`; it reports the BSI TR-03183-2 status and never fails the job.

Third, FileAssert checks the outputs. The Windows build job runs
`dotnet fileassert --results artifacts/fileassert-sbommark-{os}.trx sbommark` after the checks, which asserts that the
installer has exactly one CycloneDX 1.6 and one SPDX 2.3 SBOM named after it, that the CycloneDX SBOM names the
installed executable and the runtime packages that the application ships, and that the build wrote them before the job
uploads them for the release. The documentation job runs
`dotnet fileassert --results artifacts/fileassert-build-notes.trx build-notes`, which asserts that the dependency report
generated with `--build-dependencies` lists the build-time components.

### Test Scenarios

#### SbomMarkTool_GenerateBothFormats

**Scenario**: SbomMark self-validation generates the SBOMs of a package.

**Expected**: Writes both a CycloneDX and an SPDX document.

**Requirement coverage**: `CanvasPilot-OTS-SbomMark`.

#### SbomMarkTool_CheckPassesCleanDocument

**Scenario**: SbomMark self-validation checks an SBOM that has every minimum element.

**Expected**: The check passes with no finding.

**Requirement coverage**: `CanvasPilot-OTS-SbomMark`.

#### SbomMarkTool_CheckFailsOnFinding

**Scenario**: SbomMark self-validation checks an SBOM that lacks a minimum element.

**Expected**: The check reports the finding and fails.

**Requirement coverage**: `CanvasPilot-OTS-SbomMark`.

#### SbomMarkTool_ReportDependencies

**Scenario**: SbomMark self-validation writes the dependency report of a package.

**Expected**: Writes the dependency report of the package as Markdown.

**Requirement coverage**: `CanvasPilot-OTS-SbomMark`.

#### SbomMark_InstallerSboms

**Scenario**: After the installer is built, FileAssert checks the standalone SBOMs that the release attaches as assets.

**Expected**: The package folder contains exactly one `CanvasPilot-*-win-x64.cdx.json` file that names CycloneDX, the
subject, the installed executable, and the packages Avalonia, AgentKit, and Speech, and exactly one
`CanvasPilot-*-win-x64.spdx.json` file that names SPDX-2.3 and the subject.

**Requirement coverage**: `CanvasPilot-OTS-SbomMark`.

#### SbomMark_ReportBuildDependencies

**Scenario**: After `sbommark report --build-dependencies`, FileAssert checks the dependency report that the Build Notes
include.

**Expected**: The report contains the Dependency Report title, the Shipped Components section, the Build-Time and
Development Dependencies section, and the build-time component `SonarAnalyzer.CSharp`.

**Requirement coverage**: `CanvasPilot-OTS-SbomMark`.
