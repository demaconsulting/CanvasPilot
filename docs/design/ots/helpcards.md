## HelpCards

This document describes the integration and usage design for the `DemaConsulting.HelpCards` OTS software item.

### Purpose

HelpCards is the DEMA Consulting library that holds help as a tree of Markdown cards with front matter, checks the cards
against a grammar, renders them as an index or text, and answers an assistant tool from them. CanvasNet writes its help
as such cards, and CanvasPilot adds its own cards to them and gives the assistant the tool. It is a third-party library
from an unrelated program, so it is treated as OTS.

### Features Used

- `HelpSource` (`FromAssembly`, `Imports`) — the cards that are embedded in an assembly, and the import of the cards of
  CanvasNet so that the cards of CanvasPilot can link to them.
- `HelpCatalog` (`Create`, `Without`, `Find`, `Cards`, `Roots`, `GetChildren`, `GetSeeAlso`, `RenderIndex`) — the
  immutable catalog, with cards left out by identifier.
- `HelpCardValidator` — the check of the cards of a source or a catalog, which the tests of the cards run.
- `HelpAgentTool` — the tool that answers the index, a card, an example, and a search as text from a catalog, within
  its output limit (`MaxOutputChars`), with a longer answer given in parts that are read with `offset`.
- The build targets of the package, which embed the `Help` folder of the application library as resources.

### Integration Pattern

The library is a NuGet package reference of the application library; it is referenced directly because its build targets
are not transitive. `KnowledgeCatalog` builds the catalog once and `KnowledgeTools` wraps the agent tool in a plain
description for the tool mechanism of the provider of the language model. The library has no self-validation mode; the
OTS tests in `HelpCardsTests.cs` use a small source of cards and are the evidence that the library behaves as the
application relies on. A library upgrade re-runs them, together with the tests of the Knowledge subsystem, before it is
accepted.
