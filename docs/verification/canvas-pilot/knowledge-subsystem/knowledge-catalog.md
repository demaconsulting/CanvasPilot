### KnowledgeCatalog

#### Verification Approach

`KnowledgeCatalog` is verified with unit tests in `KnowledgeCatalogTests.cs` on the catalog of the application, which is
built from the real help cards of CanvasNet and the real cards of CanvasPilot, because the cards are the content that is
verified. The tests run the validator of HelpCards over the sources, compare the examples of the cards of CanvasPilot
with the embedded files, and compare the statements of the cards with the constants of the application. The finding,
linking, and listing of cards belong to HelpCards and are verified by its own evidence.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The validator of HelpCards finds no error in the cards of CanvasNet and of CanvasPilot together.
- The seven cards that are only about the host program are the left-out ones, they are absent, every other card of
  CanvasNet is offered (including the cards that carry the tag `hosting` and that a drawing needs), and the cards below
  a left-out card are roots.
- An identifier that is not a card, and a missing argument, are refused.
- The root card of CanvasPilot says that command-line tools and the host program cannot be run and names the tools to
  use.
- The cards of CanvasPilot are one tree, with the tree after those of CanvasNet, and the card about style kits quotes
  the names that the code uses for the tools, the folder, the style file, and the sections.
- The examples of the cards of CanvasPilot are the embedded files.
- The statements of the cards of CanvasPilot agree with the constants of the application.

#### Test Scenarios

**KnowledgeCatalog_Default_CardsAreValid**: The validator of HelpCards runs over the source of CanvasNet and the source
of CanvasPilot and finds no error. This scenario is tested by `KnowledgeCatalog_Default_CardsAreValid`.

**KnowledgeCatalog_Default_HostOnlyCardsAreAbsentAndAllOtherCardsRemain**: The left-out identifiers are the seven of the
design, they are not in the catalog, and every other card of the library is. This scenario is tested by
`KnowledgeCatalog_Default_HostOnlyCardsAreAbsentAndAllOtherCardsRemain`.

**KnowledgeCatalog_Default_VisibleCardsBelowAHiddenCardArePromotedToRoots**: The codes and the diagnostics of the
left-out card of errors are roots of the catalog. This scenario is tested by
`KnowledgeCatalog_Default_VisibleCardsBelowAHiddenCardArePromotedToRoots`.

**KnowledgeCatalog_Create_UnknownExcludedCardIdOrNullArguments_AreRefused**: An identifier that is not a card is an
`ArgumentException` and a missing argument an `ArgumentNullException`. This scenario is tested by
`KnowledgeCatalog_Create_UnknownExcludedCardIdOrNullArguments_AreRefused`.

**KnowledgeCatalog_Default_CanvasPilotCardsAreOneTreeThatQuotesTheNamesThatTheCodeUses**: The cards of CanvasPilot are
the root card and the cards below it, the tree follows those of CanvasNet, and the card about styles quotes the names of
the tools, the folder, the style file, and the sections. This scenario is tested by
`KnowledgeCatalog_Default_CanvasPilotCardsAreOneTreeThatQuotesTheNamesThatTheCodeUses`.

**KnowledgeCatalog_Default_RootCardOfCanvasPilotSaysWhatTheAssistantCannotRun**: The root card says that the tools and
the host program of the cards cannot be run and names the tools to use. This scenario is tested by
`KnowledgeCatalog_Default_RootCardOfCanvasPilotSaysWhatTheAssistantCannotRun`.

**KnowledgeCatalog_Default_CanvasPilotExamples_AreTheEmbeddedFiles**: The examples of the cards of CanvasPilot hold the
text of the embedded files. This scenario is tested by
`KnowledgeCatalog_Default_CanvasPilotExamples_AreTheEmbeddedFiles`.

**KnowledgeCatalog_Default_CanvasPilotCards_AgreeWithTheApplication**: The project file, the data folder, the folder of
attachments, the kinds of mark, and the references that the cards state are those of the application. This scenario is
tested by `KnowledgeCatalog_Default_CanvasPilotCards_AgreeWithTheApplication`.
