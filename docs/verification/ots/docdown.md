## DocDown Verification

This document provides the verification evidence for the DocDown OTS software item. Requirements for this OTS item are
defined in the DocDown OTS Software Requirements document.

### Required Functionality

DocDown reads a document into a folder of text and pictures, replaces an earlier extraction in the folder, and reports a
file that is not a document as unreadable. The application relies on each of these behaviors, so each has a requirement
and a test.

### Verification Approach

DocDown has no self-validation mode. It is verified by tests in `test/OtsSoftwareTests/DocDownTests.cs` that build the
smallest Word document that has one paragraph and a text file with the name of a Word document, and use the same calls
the application uses (`DocDownBuilder`, `AddPdf`, `AddOffice`, and `ExtractAsync` with the scratch folder set to
overwrite). The tests are the evidence that the library behaves as the application relies on, and they are run again
before a version upgrade is accepted. The tests of the ProjectTools unit cover the document tools with a stand-in
reader.

### Test Scenarios

#### DocDown_Extract_WordDocument_ProducesSummaryAndText

**Scenario**: A Word document with one paragraph is extracted twice into the same folder.

**Expected**: Both extractions are produced, the folder holds a summary, and the content file holds the text of the
paragraph.

**Requirement coverage**: `CanvasPilot-OTS-DocDown-ExtractDocument`.

#### DocDown_Extract_BrokenDocument_IsReportedUnreadableWithoutThrowing

**Scenario**: A text file with the name of a Word document is extracted.

**Expected**: The outcome is unreadable, there is an explanation, and nothing is thrown.

**Requirement coverage**: `CanvasPilot-OTS-DocDown-ReportUnreadable`.
