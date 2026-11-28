### KnowledgeTools

#### Verification Approach

`KnowledgeTools` is verified with unit tests in `KnowledgeToolsTests.cs` over the catalog of the application. The
answers of each mode are checked for the text that matters, and bad arguments are checked to be answered with a message.
Nothing is substituted in the unit itself; how the tool finds and writes cards is verified by HelpCards.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The tool is named `canvasnet_help`, its description says how to call it, and its schema is JSON that has the arguments
  `topic`, `example`, and `query`.
- A call with no arguments is answered with the index, a topic with the card, an example with its text, and a query
  with the cards that match.
- A card that is left out of the catalog is answered as an unknown topic.
- Bad arguments are answered with a message, and nothing is thrown.
- A missing catalog is refused when the tool is made.

#### Test Scenarios

**KnowledgeTools_CreateHelpTool_Descriptor_NamesTheToolAndItsArguments**: The descriptor has the name, a description,
and a schema with the arguments. This scenario is tested by
`KnowledgeTools_CreateHelpTool_Descriptor_NamesTheToolAndItsArguments`.

**KnowledgeTools_Invoke_IndexCardExampleAndQuery_AreAnsweredFromTheCatalog**: The index, a card, an example, and a query
are each answered from the catalog. This scenario is tested by
`KnowledgeTools_Invoke_IndexCardExampleAndQuery_AreAnsweredFromTheCatalog`.

**KnowledgeTools_Invoke_BadArgumentsOrHiddenCard_AreAnsweredAndNeverThrow**: Text that is not JSON, JSON that is not an
object, wrong types, and a card that is left out are each answered with a message and nothing is thrown. This scenario
is tested by `KnowledgeTools_Invoke_BadArgumentsOrHiddenCard_AreAnsweredAndNeverThrow`.

**KnowledgeTools_CreateHelpTool_NullCatalog_ThrowsArgumentNullException**: A missing catalog is refused with an
`ArgumentNullException`. This scenario is tested by
`KnowledgeTools_CreateHelpTool_NullCatalog_ThrowsArgumentNullException`.
