## CanvasNet Tool

This document describes the integration and usage design for the CanvasNet tool OTS software item. The CanvasNet
library that the application ships is a separate runtime OTS item, described in the CanvasNet design.

### Purpose

The CanvasNet tool (`DemaConsulting.CanvasNet.Tool`) is chosen to draw the pictures of the Markdown documents, such as
the SVG diagrams that SysML2Tools renders into the design document, when Pandoc compiles them.

### Features Used

- The Pandoc filter (`canvasnet pandoc-filter`), started by the Lua shim `docs/filters/canvasnet.lua`
- SVG drawing of the pictures that a document links
- Built-in self-validation suite (`--validate`)

### Integration Pattern

The CanvasNet tool is consumed as a dotnet tool restored from the tool manifest. Every document definition lists
`docs/filters/canvasnet.lua` under `filters`, so each Pandoc run in the build-docs job starts the tool once for a
document that has pictures. Tool qualification evidence is produced in the build-docs job, before the first document
is compiled, by `dotnet canvasnet --validate --results artifacts/canvasnet-self-validation.trx`. Each invocation is a
single process call with no persistent state.
