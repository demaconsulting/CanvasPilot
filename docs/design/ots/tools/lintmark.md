## LintMark

This document describes the integration and usage design for the `LintMark` OTS software item.

### Purpose

LintMark (`DemaConsulting.LintMark`) is chosen to lint and auto-fix the Markdown files of the repository, so the
documentation that is compiled into the release documents keeps one structure and format.

### Features Used

- Markdown linting against the rules in `.lintmark.yaml`
- In-place repair of fixable formatting problems (fix mode)
- Built-in self-validation suite (`--validate`)

### Integration Pattern

LintMark is consumed as a dotnet tool restored from the tool manifest. `lint.ps1` runs it over the Markdown files and
fails the lint gate on any finding; `fix.ps1` runs it in fix mode locally on the changed Markdown files, or on the
whole repository. Tool qualification evidence is produced in the quality-checks job by
`dotnet lintmark --validate --results artifacts/lintmark-self-validation.trx`. Each invocation is a single process
call with no persistent state.
