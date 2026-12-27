## SbomMark

### Purpose

SbomMark (`DemaConsulting.SbomMark.MSBuild` and `DemaConsulting.SbomMark.Tool`) is chosen to give the Windows installer
its software bill of materials (SBOM): a CycloneDX 1.6 and an SPDX 2.3 document that describe the installer, the files
it installs, and the packages that the application ships. Consumers of the installer can use them to inventory its
dependencies and match them against vulnerability data. The application ships the runtime packages that the
`OtsDependencies` model lists together with their transitive dependencies, so the SBOMs list each of them; the
build-time packages are listed only as components that do not ship.

### Features Used

- Generation of the SBOMs when the installer project is built, from the administrative image of the MSI (the files that
  the installer installs, with their hashes), written next to the MSI as `CanvasPilot-<version>-win-x64.cdx.json` and
  `CanvasPilot-<version>-win-x64.spdx.json`
- The restore graph of the published application (`project.assets.json`), which adds the packages, licenses, suppliers,
  and dependencies that the single-file executable does not expose
- A decoration file that states the license of the subject, because an installer has no nuspec
- Conformance checking (`sbommark check --profile ntia-2021`), which evaluates the SBOM against the NTIA 2021 minimum
  elements
- The dependency report (`sbommark report`), which lists the shipped and the build-time components for the Build Notes
- Built-in self-validation suite (`--validate`)

### Integration Pattern

The MSBuild extension is a build-time package reference of the installer project (`PrivateAssets="all"`), so it never
becomes part of the installer. The installer project names the subject `CanvasPilot` with the package version of the
installer, the publish folder that the installer harvests, and the restore graph of the desktop project
(`SbomMarkMsiAssetsFile`, for the `net10.0` target and the `win-x64` runtime). It sets `SbomMarkConformance` to
`ntia-2021`, so that the build evaluates the same conformance profile as the CI gate, `SbomMarkRandomIdentity` to `true`
and `SbomMarkNamespaceBaseUri` to `https://github.com/demaconsulting/CanvasPilot/sbom`, so that every build gives its
SBOMs a random SPDX document namespace and CycloneDX serial number under a namespace base that the project owns, and
`SbomMarkDecorationFile` to `sbom-decoration.yaml`, which declares the MIT license of the first-party application. The
project lists `SBM3046` and `SBM3049` in `WarningsNotAsErrors`, so that a stale license review stays a visible warning
and does not fail a dependency bump. None of the shipped dependencies needs a reviewed license conclusion for the NTIA
2021 gate, so the project declares no `SbomMarkConclude` item; the informational BSI TR-03183-2 status lists the
components that have no concluded license. The upstream data-quality findings that the SBOM of the Avalonia package
causes for the components that only it describes stay visible as `SBM7308` warnings, which do not fail the gate.

The `sbommark` command is also consumed as a dotnet tool restored from the tool manifest. Every CI build job runs
`dotnet sbommark --validate --results artifacts/sbommark-self-validation-{os}.trx` before the build. After the installer
is built, the Windows build job runs `dotnet sbommark check <sbom> --profile ntia-2021` for the CycloneDX and the SPDX
SBOM, which fails the build on any finding. A further informational step runs
`dotnet sbommark check <sbom> --profile bsi-tr-03183-2` and never fails the job. The `verify` and `extract` commands
apply to `.nupkg` packages and are not used, because the installer SBOMs are standalone files. The job then runs
`dotnet fileassert --results artifacts/fileassert-sbommark-{os}.trx sbommark`, which asserts that the installer has one
CycloneDX and one SPDX SBOM named after it, and stores the results as OTS evidence. The job uploads the two files with
the MSI, so that the release attaches them as assets. The documentation job runs
`dotnet sbommark report <sbom> --depth 1 --dependencies all --group license --build-dependencies` on the SBOM of the
Windows build, which is the installer that the release publishes, and includes the result in the Build Notes; its
FileAssert `build-notes` assertions check that the report lists the build-time components. Each invocation is a single
process call with no persistent state.
