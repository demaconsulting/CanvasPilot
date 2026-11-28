### SpokenReplyText

#### Verification Approach

`SpokenReplyText` is verified with unit tests in `SpokenReplyTextTests.cs`. Short Markdown texts are converted and the
spoken words are compared exactly. Streaming is tested by appending pieces and comparing what each call releases.
Nothing is substituted.

#### Test Environment

The standard test environment for unit tests; no display and no speech engine are required.

#### Acceptance Criteria

- A formatted paragraph is read as its words, a link as its text, and headings and items as sentences of their own.
- Code, file paths, URLs, tables, rules, and HTML are left out.
- Streamed pieces release each finished sentence once; decimals, abbreviations, and file names do not end a sentence.
- An open fence and a line that does not start with a letter are held back; `Finish` releases the rest.

#### Test Scenarios

**SpokenReplyText_ToSpeech_FormattedParagraph_ReadsTheWordsWithoutSymbols**: Bold, italic, and plain text give the
words only. This scenario is tested by SpokenReplyText_ToSpeech_FormattedParagraph_ReadsTheWordsWithoutSymbols.

**SpokenReplyText_ToSpeech_HeadingsAndListItems_BecomeSentences**: Each heading and item is a sentence. This scenario
is tested by SpokenReplyText_ToSpeech_HeadingsAndListItems_BecomeSentences.

**SpokenReplyText_ToSpeech_Links_AreReadAsTheirText**: A link gives its text only. This scenario is tested by
SpokenReplyText_ToSpeech_Links_AreReadAsTheirText.

**SpokenReplyText_ToSpeech_UrlsTablesRulesAndHtml_AreLeftOut**: These constructs give no words. This scenario is tested
by SpokenReplyText_ToSpeech_UrlsTablesRulesAndHtml_AreLeftOut.

**SpokenReplyText_ToSpeech_FencedCode_IsLeftOut**: A fenced block gives no words. This scenario is tested by
SpokenReplyText_ToSpeech_FencedCode_IsLeftOut.

**SpokenReplyText_ToSpeech_InlineCodeAndFilePaths_AreLeftOut**: Inline code that is not a plain phrase and file paths
give no words. This scenario is tested by SpokenReplyText_ToSpeech_InlineCodeAndFilePaths_AreLeftOut.

**SpokenReplyText_Append_StreamedPieces_ReleasesOnlyFinishedSentences**: Pieces release a sentence once, when it ends.
This scenario is tested by SpokenReplyText_Append_StreamedPieces_ReleasesOnlyFinishedSentences.

**SpokenReplyText_Append_OpenFence_HoldsBackUntilClosedAndSpeaksNothingOfIt**: Nothing is released from an open fence.
This scenario is tested by SpokenReplyText_Append_OpenFence_HoldsBackUntilClosedAndSpeaksNothingOfIt.

**SpokenReplyText_Append_DecimalsAbbreviationsAndFileNames_DoNotEndASentence**: Decimals, abbreviations, and file
names stay inside a sentence. This scenario is tested by
SpokenReplyText_Append_DecimalsAbbreviationsAndFileNames_DoNotEndASentence.

**SpokenReplyText_Append_LineNotStartingWithALetter_IsHeldUntilItEnds**: Such a line is held until its end. This
scenario is tested by SpokenReplyText_Append_LineNotStartingWithALetter_IsHeldUntilItEnds.

**SpokenReplyText_Finish_UnfinishedSentence_IsReleased**: `Finish` releases the text that is left. This scenario is
tested by SpokenReplyText_Finish_UnfinishedSentence_IsReleased.
