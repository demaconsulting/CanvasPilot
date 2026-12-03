## TextLint Verification

This document provides the verification evidence for the `TextLint` OTS software item.

### Required Functionality

DemaConsulting.TextLint.Tool reports misspelled words in the files configured in `.textlint.yaml`, accepting the
technical terms of its dictionary. `lint.ps1` runs it in the CI quality-checks job, so a successful pipeline run is
evidence that the configured files passed the spell check.

### Verification Approach

The quality-checks job runs `dotnet textlint --validate --results artifacts/textlint-self-validation.trx`,
exercising the tool's built-in self-validation suite and recording the results for ReqStream. The same job then runs
`lint.ps1 -All`, which spell-checks the real repository and fails the build on any reported word.

### Test Scenarios

#### TextLintTool_CheckCleanFile

**Scenario**: Self-validation checks a file without spelling errors.

**Expected**: No word is reported and the tool exits 0.

**Requirement coverage**: `CanvasPilot-OTS-TextLint-SpellCheck`.

#### TextLintTool_CheckMisspelling

**Scenario**: Self-validation checks a file with a misspelled word.

**Expected**: The word is reported and the tool exits non-zero.

**Requirement coverage**: `CanvasPilot-OTS-TextLint-SpellCheck`.

#### TextLintTool_CheckSettingsFile

**Scenario**: Self-validation checks files through a settings file.

**Expected**: The files and options of the settings file are applied.

**Requirement coverage**: `CanvasPilot-OTS-TextLint-SpellCheck`.

#### TextLintTool_CheckTechnicalTerms

**Scenario**: Self-validation checks a file with technical terms listed in the settings.

**Expected**: The listed terms are accepted.

**Requirement coverage**: `CanvasPilot-OTS-TextLint-SpellCheck`.
