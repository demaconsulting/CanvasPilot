## xUnit

This document describes the integration and usage design for the `xUnit` OTS software item.

### Purpose

xUnit (`xunit.v3.mtp-v2` together with `xunit.runner.visualstudio`) is chosen as the unit-testing framework
for the project. It provides test discovery and execution and emits TRX result files that serve as
the traceability evidence consumed by ReqStream.

### Features Used

- `[Fact]` and `[Theory]` test discovery and execution
- Microsoft.Testing.Platform integration for `dotnet test`, selected by the `test.runner` setting in `global.json`
- TRX result file output through the `Microsoft.Testing.Extensions.TrxReport` extension
- Code coverage through the `coverlet.MTP` extension
- Assembly fixtures (`AssemblyFixture`), which the shared `SerializedTestRun` fixture uses to make the test projects run
  one after the other
- Test collections (`[CollectionDefinition]` with `DisableParallelization`), which the shared `ProcessStateCollection`
  uses to run the classes that touch process-wide state one at a time

### Integration Pattern

xUnit is consumed as a NuGet package reference in the test projects. Tests run via `dotnet test`,
which discovers and executes the `[Fact]` and `[Theory]` tests and writes TRX result files that
ReqStream consumes for requirements traceability. xUnit does not provide a self-validation mode; the
project's own passing test suite is the integration evidence. No additional initialization or
disposal is required beyond the standard test runner lifecycle.

The test projects run on Microsoft.Testing.Platform v2 (`xunit.v3.mtp-v2`), which the `coverlet.MTP` coverage
extension needs. They stay on xUnit v3 3.x because `Avalonia.Headless.XUnit`, which runs the headless user interface
and OTS tests, is built against it. In CI, `dotnet test` runs with `--coverlet --coverlet-output-format opencover` and
writes one `coverage.opencover.*.xml` file for each test project, which SonarScanner uploads. `coverlet.MTP` leaves
compiler-generated code out of the report by default. This matters for an Avalonia application: the compiled XAML
holds compiler-generated types whose names contain control characters, which the OpenCover XML format can't store.

`dotnet test` on the solution starts the test host of every test project at the same moment, and the hosts compete
for the processor; tests that depend on timing then fail now and then, although they pass when their project runs
alone. The one source file `test/SerializedTestRun.cs` is therefore compiled into each of the three test projects as an
assembly fixture. Before its first test a host takes an exclusive lock on one file in the temporary folder, and it
releases the lock after its last test, so the projects run one after the other. The lock belongs to the operating
system's open file, so a host that is killed releases it, and a host that cannot get the lock within ten minutes, or
cannot use the file, runs its tests anyway.

Within a project, xUnit runs the test classes in parallel. The classes that touch state the whole process shares (the
console, the current directory, environment variables, or paths relative to the current directory) would race each other
and the tests that read the same state, so they carry `[Collection(ProcessStateCollection.Name)]`. The one source file
`test/ProcessStateCollection.cs`, compiled into each test project like `test/SerializedTestRun.cs`, declares that
collection once with `DisableParallelization = true`, so its classes run one at a time and never beside another test.
