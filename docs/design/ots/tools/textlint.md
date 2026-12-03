## TextLint

This document describes the integration and usage design for the `TextLint` OTS software item.

### Purpose

TextLint (`DemaConsulting.TextLint.Tool`) is chosen to spell-check the documentation, configuration, and source
files of the repository against US English, accepting the technical terms listed in `.textlint.yaml`.

### Features Used

- Spell checking of the files and globs configured in `.textlint.yaml`
- The dictionary of accepted technical terms in `.textlint.yaml`
- Built-in self-validation suite (`--validate`)

### Integration Pattern

TextLint is consumed as a dotnet tool restored from the tool manifest. `lint.ps1` runs `dotnet textlint` and fails
the lint gate on any reported word. Tool qualification evidence is produced in the quality-checks job by
`dotnet textlint --validate --results artifacts/textlint-self-validation.trx`. Each invocation is a single process
call with no persistent state.
