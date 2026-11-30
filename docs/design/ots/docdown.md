## DocDown

This document describes the integration and usage design for the `DemaConsulting.DocDown` OTS software item.

### Purpose

DocDown is the DEMA Consulting set of libraries that reads PDF and Microsoft Office documents (Word, Excel, PowerPoint,
and Visio) into a folder of files: a summary, the text and tables as Markdown, the comments of reviewers, and the
pictures that are embedded in the document. CanvasPilot uses it so that the copilot can take wording, data, and pictures
from the documents of the user. It is a third-party library from an unrelated program, so it is treated as OTS.

### Features Used

- `DocDownBuilder` (`AddPdf`, `AddOffice`, `Build`) — makes the engine that reads the formats of the two packages.
- `DocDownEngine.ExtractAsync` with `ExtractionOptions.ScratchFolder` set to overwrite — reads one document into a
  folder and replaces an earlier extraction in it.
- `ExtractionResult.Outcome` and `Failure.Explanation` — tell whether the document could be read and why not.
- The files of an extraction: `summary.txt`, `content.md`, `review-comments.md`, and `images/`.

The rendering add-ons are not used, because CanvasNet draws the pages of a document.

### Integration Pattern

The packages `DemaConsulting.DocDown.Pdf` and `DemaConsulting.DocDown.Office` are NuGet package references of the
application library. `DocDownDocumentExtractor` is the only code that touches them; it hides them behind
`IDocumentExtractor`, so the tests of the document tools use a stand-in. The libraries have no self-validation mode; the
OTS tests in `DocDownTests.cs` read a small Word document that the test builds and a file that is not a document, and
are the evidence that the library behaves as the application relies on. A library upgrade re-runs them, together with
the tests of the ProjectTools unit, before it is accepted.
