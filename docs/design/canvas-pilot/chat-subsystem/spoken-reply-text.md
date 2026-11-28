### SpokenReplyText

![Chat Structure](ChatSubsystemView.svg)

#### Purpose

`SpokenReplyText` turns the Markdown text of a reply of the copilot, as it streams in, into sentences that can be read
aloud. A listener must hear the words only, so the unit leaves out what a voice would read as symbols or noise: fenced
code, inline code that is not a plain phrase, URLs, file paths, tables, rules, HTML, and pictures. It reads the lines
with the block rules of the `ReplyMarkdown` unit, so that a heading, an item, and a fence mean the same in the text
that is drawn and in the text that is spoken.

#### Data Model

- `ToSpeech(markdown)` is static and holds no state.
- An instance keeps the text that has not yet been released as a sentence, and whether a fence is open.
- A link is read as its text. A heading or a list item is a sentence of its own.
- A sentence ends at `.`, `!`, or `?` followed by white space. An abbreviation (such as `e.g`, `i.e`, `etc`, `vs`,
  `mr`, `dr`, or `fig`), a single letter, a decimal number, and a file name do not end one.

#### Key Methods

**ToSpeech(markdown)**: reads a whole text and returns the words to speak, with one sentence for each block.

**Append(piece)**: adds a piece of the streaming text and returns the sentences that are now finished. A sentence is
released once. The end of a line is released early only when the line starts with a letter, because a line that starts
with a digit or a symbol may be the start of a list or a table whose meaning can still change. Nothing is released
inside a fence that is open, and nothing of it is ever spoken.

**Finish()**: releases the text that is left, as when the reply is complete.

#### Error Handling

The unit does not throw for any text. A text with nothing to speak gives no sentence, and a missing piece is refused as
an argument error.

#### Dependencies

- `ReplyMarkdown`: the block rules for headings, items, and fences.

#### Callers

- `SpokenReplies` gives every reply its own instance and feeds it the text so far.
