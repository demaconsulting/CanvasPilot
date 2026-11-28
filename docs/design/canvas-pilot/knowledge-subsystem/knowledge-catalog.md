### KnowledgeCatalog

![Knowledge Structure](KnowledgeSubsystemView.svg)

#### Purpose

`KnowledgeCatalog` builds the catalog of knowledge cards of the application: the help cards of CanvasNet and the cards
of CanvasPilot that are embedded in the application, without the few cards that are only about the program that hosts
CanvasNet.

#### Data Model

- The catalog and its cards are those of HelpCards: a `HelpCatalog` of `HelpCard` values, each with an `Id` (the path,
  for example `svg/framed-figure`), `Name`, `ParentId`, `Title`, `Summary`, `Tags`, `Aliases`, `Body`, `ChildIds`,
  `SeeAlsoIds`, and `Examples`.
- The cards of CanvasPilot are Markdown files with front matter under the `Help` folder of the application library,
  with `_source.md` that names the source `canvaspilot` and its schema, and their examples are files next to the cards
  that name them with `file:`. The project file of the library references the `DemaConsulting.HelpCards` package, whose
  build targets embed the folder as `DemaConsulting.CanvasPilot.Help/...`.
- The cards of CanvasPilot are the root card `canvaspilot` and the cards below it: `project-layout`, `deliverables`,
  `marks`, `preview`, and `styles`, which tells the assistant how to draw in the style of the project and when to call
  `style_get` and `style_check`. The names of the tools, of the folder of the kits of a project, of the style file, and
  of the sections of the style that the cards quote are checked against the constants of the code.
- `ExcludedCardIds` is the list of identifiers of the cards that are left out, each only about the program that hosts
  CanvasNet:

  | Card | Why it is left out |
  | --- | --- |
  | `errors` | How a host program receives a failure (exceptions, error constants) and sets strict mode. |
  | `mermaid/options` | The render options of a diagram that the host program sets in code. |
  | `plantuml/options` | The same for a PlantUML diagram. |
  | `scad/options` | The same for a model: variables, time, and triangle budget set by the host program. |
  | `svg/options` | The same for a drawing: size, scale, background, folder, and file-access policy. |
  | `vega-lite/options` | The same for a chart; the params of a link are in `vega-lite/params`. |
  | `svg/flatten` | The host program's operation that writes a drawing copy for browsers and other SVG readers. |

  The other cards that carry the CanvasNet tag `hosting` are offered: `files`, `pdf`, `pptx`, `vsdx`, `raster`,
  `scad/views`, `vega-lite/params`, `positions`, and `positions/selectors` tell how a drawing embeds a page, a picture,
  or a file, how a link sets a view or a param, and what a callout binds to. The children of `errors`, the codes and the
  diagnostics, are offered and move to the top level.

#### Key Methods

**Default**: builds the catalog of the application on first use, once and thread-safe, from the CanvasNet help, the
embedded cards, and `ExcludedCardIds`.

**Create(source, excludedCardIds)**: the internal builder, used by `Default` and by tests. It adds the source to the
cards of CanvasNet and leaves out the cards of the list with the `Without` operation of HelpCards, which refuses an
identifier that is not a card, moves the cards below a left-out card up to the nearest card that is offered or to the
top level, drops left-out cards from the related cards, and writes a link to one as its title.

**CanvasPilotSource**: the source of the cards of the application, which imports the source of CanvasNet so that its
cards can link to the cards of CanvasNet.

#### Error Handling

A malformed embedded card, or one that does not fit the tree, is an exception of HelpCards that names the file and the
line; because the default catalog is lazy, the exception is raised at first use, and the tests load it and run the
validator over the sources, so a malformed card fails the build and not the user. A missing argument is an
`ArgumentNullException`, and an identifier of a card that does not exist an `ArgumentException`. The unit performs no
I/O except reading embedded resources and logs nothing.

#### Dependencies

- **CanvasNet** (OTS): the source of the help cards and its tags.
- **HelpCards** (OTS): the catalog, the source, and the removal of cards.

#### Callers

- The instructions of the assistant write the index of the catalog, and the tool for an assistant answers from it.
