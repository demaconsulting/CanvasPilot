## CanvasNet Tool Verification

This document provides the verification evidence for the CanvasNet tool OTS software item. The CanvasNet library that
the application ships is a separate runtime OTS item with its own verification.

### Required Functionality

The CanvasNet tool draws the pictures of the Markdown documents through its Pandoc filter. Every document definition
runs the filter, so a successful build-docs job is evidence that the filter ran for every release document.

### Verification Approach

The build-docs job runs `dotnet canvasnet --validate --results artifacts/canvasnet-self-validation.trx` before the
first document is compiled, exercising the tool's built-in self-validation suite and recording the results for
ReqStream. The FileAssert tests of each document then confirm that the documents that the filter took part in were
written.

### Test Scenarios

#### CanvasNetTool_PandocFilter

**Scenario**: Self-validation runs the Pandoc filter on a document with pictures.

**Expected**: The filter returns the document with its pictures drawn.

**Requirement coverage**: `CanvasPilot-OTS-CanvasNetTool-PandocFilter`.

#### CanvasNetTool_RenderSvg

**Scenario**: Self-validation draws an SVG drawing.

**Expected**: The picture is drawn without error.

**Requirement coverage**: `CanvasPilot-OTS-CanvasNetTool-PandocFilter`.
