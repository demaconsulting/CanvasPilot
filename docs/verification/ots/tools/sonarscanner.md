## SonarScanner Verification

This document provides the verification evidence for the `SonarScanner` OTS software item.

### Required Functionality

SonarScanner submits the static analysis and coverage of the build to SonarCloud, whose quality gate SonarMark
reports in the Code Quality document.

### Verification Approach

SonarScanner has no self-validation, so it is verified by the evidence of its CI run. After the
`dotnet dotnet-sonarscanner end` step, the CI build job runs
`dotnet fileassert --results artifacts/fileassert-sonarscanner-{os}.trx sonarscanner`, which asserts that the
scanner wrote its `report-task.txt` file with the identifier of the analysis task it submitted to SonarCloud.
This needs network access to SonarCloud and a valid `SONAR_TOKEN`, so the evidence exists only in CI.

### Test Scenarios

#### SonarScanner_AnalysisSubmitted

**Scenario**: The build job runs the scanner's `begin` and `end` steps around the build and tests.

**Expected**: `.sonarqube/**/report-task.txt` exists and contains `ceTaskId=`.

**Requirement coverage**: `CanvasPilot-OTS-SonarScanner-Analysis`.
