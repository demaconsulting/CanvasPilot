## Knowledge

### Verification Approach

The `Knowledge` subsystem is verified by integration tests defined in `KnowledgeSubsystemTests.cs`. The tests use the
real catalog of the application, with the help cards of CanvasNet, the cards of CanvasPilot that are embedded in the
application, and the list that leaves out the cards that are only about the host program, the way the assistant uses it.
They check the observable result: which cards are offered, that no card that is only about the host program is present
and the cards for embedding pages and files are, that the catalog is one value that many readers share, that a search
finds the cards that answer a question, and that the tool answers from the catalog.

### Test Environment

N/A - standard test environment. The tests read embedded resources only; no network, display, or special permission is
needed.

### Acceptance Criteria

- All subsystem tests pass with zero failures.
- The catalog has a card for every drawing format of CanvasNet and the cards of CanvasPilot, has the cards for embedding
  pages, pictures, and files, and has none of the cards that are only about the host program.
- Many threads that ask for the default catalog get the same one.
- The search of the catalog of the application finds the card of a format, the cards of CanvasPilot, and nothing for a
  word that no card has.
- The tool of the application answers the index, a card, an example, and a search from the catalog of the application,
  and answers bad arguments with a message.

### Test Scenarios

**KnowledgeSubsystem_Default_OffersDrawingCardsOfCanvasNetAndCanvasPilotWithoutHostOnlyCards**: The catalog holds the
cards for SVG, Mermaid, PlantUML, OpenSCAD, Vega-Lite, and composition, and the tree of CanvasPilot; the cards for
files, PDF, PowerPoint, Visio, raster pictures, views of a model, and params of a chart are offered; the cards of
errors, SVG options, and flattening, which are only about the host program, are absent. This scenario is tested by
`KnowledgeSubsystem_Default_OffersDrawingCardsOfCanvasNetAndCanvasPilotWithoutHostOnlyCards`.

**KnowledgeSubsystem_Default_IsOneSharedCatalogReadableFromManyThreads**: Eight tasks ask for the default catalog at the
same time and all get the same object that a later request gets. This scenario is tested by
`KnowledgeSubsystem_Default_IsOneSharedCatalogReadableFromManyThreads`.

**KnowledgeSubsystem_Search_QuestionsAboutDrawing_FindTheCardsThatAnswerThem**: The search of the catalog of the
application finds the card of the Gantt chart for `gantt chart`, the card of the marks for a question about reading the
marks of a message, and the card of the layout of a project for `project folder layout`, and nothing for a nonsense
word. This scenario is tested by `KnowledgeSubsystem_Search_QuestionsAboutDrawing_FindTheCardsThatAnswerThem`.

**KnowledgeSubsystem_Tools_HelpTool_AnswersFromTheApplicationCatalog**: The tool made for the catalog of the
application, called by the JSON text that an assistant sends, answers the index, the card of the layout of a project,
the text of an example of the card of the marks, and a search for a Gantt chart, and answers text that is not JSON with
an error message. This scenario is tested by `KnowledgeSubsystem_Tools_HelpTool_AnswersFromTheApplicationCatalog`.
