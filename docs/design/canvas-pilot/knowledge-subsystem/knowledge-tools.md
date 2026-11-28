### KnowledgeTools

![Knowledge Structure](KnowledgeSubsystemView.svg)

#### Purpose

`KnowledgeTools` describes the tool that gives an assistant the drawing knowledge. The assistant is given the compact
index of the cards in its prompt and calls the tool for the cards, examples, and searches it needs; this unit says what
the tool is called, how to call it, and what it answers. The description is plain values, so it can be handed to the
tool mechanism of any provider of a language model that is chosen later.

#### Data Model

- `KnowledgeTool` is a record of the name, the description, the JSON Schema of the arguments as a JSON text, and a
  function `Invoke` that takes the arguments as a JSON text and returns the answer as text.
- The tool is `canvasnet_help` (`HelpToolName`). It is the HelpCards agent tool over the catalog, so its arguments are
  the optional strings `topic` (a card by identifier, path, or other name), `example` (the name of an example),
  `query` (words to search for), `source`, and `tag` (which narrow a search), and the number `maxResults`.
- The unit holds no state of its own: the function keeps the catalog that it was made with, which does not change.

#### Key Methods

**CreateHelpTool(catalog)**: makes the tool from the catalog. A missing catalog is refused.

**CreateAll(catalog)**: returns every tool; today only `canvasnet_help`. A missing catalog is refused.

**Invoke(argumentsJson)**: reads the arguments and answers, with no arguments, the index of the cards; with `example`,
the text of the example in a fenced block, or the choices when several cards have one of that name; with `topic`, the
card with its examples; and with `query`, the cards that the search finds. A topic or example that no card has is
answered with a message that names what was not found and the cards that are closest.

#### Error Handling

The function does not throw. Text that is not JSON, JSON that is not an object, and a value that is not of the right
type are answered with a message that says what is wrong and what to send, so the assistant can send a correct call. A
card that is left out of the catalog is answered as an unknown topic. Only the call that makes the tool refuses a
missing catalog, with an `ArgumentNullException`. The unit performs no I/O and logs nothing, and is safe for concurrent
use.

#### Dependencies

- **KnowledgeCatalog** unit: the cards, their paths, and their examples.
- **HelpCards** (OTS): the tool that answers from a catalog.

#### Callers

- The AI copilot (through `AgentToolRegistry`, as the tool `canvasnet_help`) hands the tool to its provider and calls
  `Invoke` with the arguments that the model sends.
