## Knowledge

![Knowledge Structure](KnowledgeSubsystemView.svg)

### Overview

The `Knowledge` subsystem holds what the AI copilot needs to know to draw with
the formats CanvasNet draws and to work in a CanvasPilot project. The knowledge is a tree of cards, held, searched, and
written as text by the DemaConsulting.HelpCards library. Each card has a title, a one-line summary, tags, other names, a
body in Markdown that links to other cards and examples, related cards, and examples with their text. The cards come
from two places: the help of CanvasNet, which tells how to write each format and is as current as the library that draws
the files, and cards of CanvasPilot that are embedded in the application and tell what the library cannot know: where
files go in a project, how to make the picture the user uses, how to read the marks and attachments of a message, and
what the user sees. None of it depends on the user interface, on any provider of a language model, or on any agent
library, so the knowledge can be given to any provider of the copilot.

The subsystem contains two units: `KnowledgeCatalog`, which builds the catalog of the application, and `KnowledgeTools`,
which describes the tool the assistant calls to get the cards. It depends on CanvasNet for the help cards and on
HelpCards for the catalog and the tool, and on `Project`, `Composer`, and `Annotation` only in its tests, which check
that what the cards of CanvasPilot say about the application is what the code says.

### Interfaces

**KnowledgeCatalog**: The catalog of cards.

- *Type*: In-process static class that gives a HelpCards `HelpCatalog`.
- *Role*: Provider.
- *Contract*: `Default` is the catalog of the application, built on first use, once. `ExcludedCardIds` lists the cards
  of CanvasNet that are left out, and `CanvasPilotSource` is the source of the cards of CanvasPilot. The catalog gives
  `Cards`, `Roots`, `Find`, `GetChildren`, `GetSeeAlso`, `FindExamples`, `Search`, `Render`, and `RenderIndex`.
- *Constraints*: Immutable after it is built and safe for concurrent use. A malformed embedded card is an exception that
  names the card file.

**KnowledgeTools**: The tool that an assistant calls to get the knowledge.

- *Type*: In-process static class, with the immutable value `KnowledgeTool`.
- *Role*: Provider.
- *Contract*: `CreateHelpTool` and `CreateAll` give the tool `canvasnet_help`: a name, a description, the JSON Schema of
  its arguments as a JSON text, and a function that takes the arguments as a JSON text and returns text. With no
  arguments it answers the index; with `topic` a card; with `example` the text of an example; with `query` the cards
  that fit some words.
- *Constraints*: The function never throws; arguments that cannot be used are answered with a message that says what to
  send. The same arguments on the same cards give the same answer. Safe for concurrent use.

### Design

**Add the sources, then leave cards out.** The catalog is made by adding the source of CanvasNet and the source of
CanvasPilot, which imports it so that its cards can link to the cards of CanvasNet, to one HelpCards catalog, and then
leaving out the cards of `ExcludedCardIds`. The filter of the library works by tags only, so the exclusion by identifier
is done here, on the catalog that was built. The cards of CanvasPilot are one new tree, `canvaspilot`, which follows the
trees of CanvasNet; none of them is left out.

**Which cards are left out, and why by identifier.** CanvasNet puts the tag `hosting` on sixteen cards, but the tag
means "something a host program decides", and for more than half of them a drawing needs it: the formats that are
embedded as pages (`pdf`, `pptx`, `vsdx`), the raster pictures (`raster`), the files a document may reference (`files`),
the fragments that set a view or a param of a link (`scad/views`, `vega-lite/params`), and the positions that a callout
binds to (`positions`, `positions/selectors`). A rule such as "hosting and not tagged with a format" does not separate
them, because the cards of the options of a format carry the tag of that format. So the exclusion is a list of
identifiers, which is exact, is reviewed card by card, and fails loudly: the catalog refuses an identifier that is not a
card, so a card that CanvasNet renames or removes fails the build instead of being offered silently. A card that a later
version of CanvasNet adds is offered until it is reviewed. The cards that are left out, and why, are listed in the
design of the `KnowledgeCatalog` unit.

The children of `errors`, the codes and the diagnostics, stay: they explain what the preview shows, and they move to the
top level. HelpCards keeps what is left consistent: a related card that is left out is dropped from the list of related
cards, and a link to it in a body is written as its title, so no identifier, list, index line, or search result names a
card that is not offered. The cards that are offered still contain some wording for the host program (a command-line
tool, Pandoc, the classes of CanvasNet); the root card of CanvasPilot tells the assistant that it cannot run those and
which tools to use instead (`canvasnet_help` and the file tools).

**Validated cards.** The cards of CanvasPilot follow the HelpCards card grammar, and a test runs the validator of
HelpCards over the sources, so a card with a broken link, a malformed example, or an unknown tag fails the build and not
the user.

**Deterministic and shared.** The default catalog is built once, thread-safe, from embedded resources only, so no file
or network is touched and every caller sees the same tree.

**A compact index and cards on demand.** The whole text of the cards is many times what a prompt can hold, so an
assistant is given an index and asks for the cards it needs. The size of the index has a limit that the tests check on
the real catalog, so a card that makes it too large fails the build.

**A tool that answers in messages.** The assistant reaches the cards through one tool whose description is plain values
and whose function takes and returns text, so that it can be handed to the tool mechanism of any provider that is
chosen later. The function never throws, because an assistant corrects itself from a message that says what to send
and cannot from an exception.

### Dependencies

- **KnowledgeCatalog** unit: the catalog of cards.
- **KnowledgeTools** unit: the tool for an assistant, which answers from the catalog.
- **CanvasNet** (OTS): the help cards of the drawing formats.
- **HelpCards** (OTS): the card catalog, its card grammar and validator, and the tool that answers from a catalog.

The view below shows the dependencies between the units of this subsystem and on the libraries, from the SysML2 model.

![Knowledge dependencies](KnowledgeSubsystemDependencyView.svg)
