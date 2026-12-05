## HelpCards Verification

This document provides the verification evidence for the HelpCards OTS software item. Requirements for this OTS item are
defined in the HelpCards OTS Software Requirements document.

### Required Functionality

HelpCards builds a catalog of cards from sources, leaves cards out by identifier, writes the index, checks the cards
against its grammar, and answers the tool of the assistant. The application relies on each of these behaviors, so each
has a requirement and a test.

### Verification Approach

HelpCards has no self-validation mode. It is verified by tests in `test/OtsSoftwareTests/HelpCardsTests.cs` that use a
small source of cards made with `HelpSource.FromFiles`, with the same calls the application uses (`HelpCatalog.Create`,
`Without`, `RenderIndex`, `HelpCardValidator`, and `HelpAgentTool.Create`). The tests are the evidence that the library
behaves as the application relies on, and they are run again before a version upgrade is accepted. The tests of the
Knowledge subsystem repeat part of this evidence through the application's own catalog.

### Test Scenarios

#### HelpCards_Catalog_LeavesCardsOutByIdentifierAndKeepsTheRestConsistent

**Scenario**: A card that has a card below it and that another card relates to is left out of the catalog, and an
identifier that is not a card is given.

**Expected**: The card is gone, the card below it is a root, no card relates to it, and the unknown identifier is
refused with an `ArgumentException`.

**Requirement coverage**: `CanvasPilot-OTS-HelpCards-ProvideCatalog`.

#### HelpCards_RenderIndex_LimitsTheDepth

**Scenario**: The index is written as Markdown with a depth of zero and with no limit.

**Expected**: The top-level index has the root cards only and the full index also has the card below a root.

**Requirement coverage**: `CanvasPilot-OTS-HelpCards-ProvideCatalog`.

#### HelpCards_Validator_AcceptsGoodCardsAndReportsABrokenLink

**Scenario**: The validator checks a well-formed source and a source with a link to a card that does not exist.

**Expected**: The first source is valid and the second has a problem.

**Requirement coverage**: `CanvasPilot-OTS-HelpCards-ValidateCards`.

#### HelpCards_AgentTool_AnswersIndexCardExampleAndSearchAndNeverThrows

**Scenario**: The tool of a catalog is called with no arguments, a topic, an example, a query, and text that is not
JSON.

**Expected**: The answers are the index, the card, the text of the example, the cards that match, and a message that the
text is not valid JSON; nothing is thrown.

**Requirement coverage**: `CanvasPilot-OTS-HelpCards-AnswerAgentTool`.

#### HelpCards_AgentTool_LongCard_PagesWithinTheLimitAndReturnsTheWholeCardOnce

**Scenario**: A tool with the smallest output limit (1,000 characters) is asked for a card of 80 numbered paragraphs,
about 6,000 characters, and then with each next offset its answers give until there is none.

**Expected**: The card comes in several parts. Each part fits the limit, names the offset of the next part, and holds
the slice of the full answer from its own offset to the next. Every paragraph is in exactly one part, in order.

**Requirement coverage**: `CanvasPilot-OTS-HelpCards-PageLongAnswers`.
