// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using DemaConsulting.CanvasPilot.ChatSubsystem;

namespace DemaConsulting.CanvasPilot.Tests;

/// <summary>
///     Unit tests for <see cref="SpokenReplyText" />, which turns the Markdown of a reply into the words to read aloud.
///     The unit has no dependencies of its own besides the Markdown reader of the transcript.
/// </summary>
public sealed class SpokenReplyTextTests
{
    /// <summary>
    ///     Test that a paragraph with bold, italic, and a plain code word is read as its words without any Markdown
    ///     symbol.
    /// </summary>
    [Fact]
    public void SpokenReplyText_ToSpeech_FormattedParagraph_ReadsTheWordsWithoutSymbols()
    {
        // Arrange: a paragraph with emphasis and a code word
        const string markdown = "I made the **title** larger and the *box* `blue`.";

        // Act: convert
        var spoken = SpokenReplyText.ToSpeech(markdown);

        // Assert: the words only
        Assert.Equal("I made the title larger and the box blue.", spoken);
    }

    /// <summary>
    ///     Test that headings and list items are each read as a sentence without their markers.
    /// </summary>
    [Fact]
    public void SpokenReplyText_ToSpeech_HeadingsAndListItems_BecomeSentences()
    {
        // Arrange: a heading and a numbered and a bulleted list
        const string markdown = "## Changes\n\n1. Made the title larger\n2. Colored the box\n- Moved the legend\n";

        // Act: convert
        var converter = new SpokenReplyText();
        var sentences = converter.Append(markdown).Concat(converter.Finish()).ToList();

        // Assert: each is a sentence with a period, and no marker is left
        Assert.Equal(["Changes.", "Made the title larger.", "Colored the box.", "Moved the legend."], sentences);
    }

    /// <summary>
    ///     Test that a fenced block of code is left out entirely, and the text around it is read.
    /// </summary>
    [Fact]
    public void SpokenReplyText_ToSpeech_FencedCode_IsLeftOut()
    {
        // Arrange: text, a block of code, and more text
        const string markdown = "Here is the drawing:\n\n```svg\n<svg width=\"100\"><rect x=\"1\"/></svg>\n```\n\nIt has one box.";

        // Act: convert
        var spoken = SpokenReplyText.ToSpeech(markdown);

        // Assert: none of the code is read
        Assert.Equal("Here is the drawing: It has one box.", spoken);
    }

    /// <summary>
    ///     Test that code in a line that is not a plain word, and file paths and file names, are left out.
    /// </summary>
    [Fact]
    public void SpokenReplyText_ToSpeech_InlineCodeAndFilePaths_AreLeftOut()
    {
        // Arrange: inline code with symbols, a path, a Windows path, and a file name
        const string markdown =
            "I wrote `chart.svg` with `fill=\"#00f\"` to drawings/chart.svg and C:\\work\\out.png. Open diagram.mmd to see it.";

        // Act: convert
        var spoken = SpokenReplyText.ToSpeech(markdown);

        // Assert: only the words are left, and the sentences keep their ends
        Assert.Equal("I wrote with to and. Open to see it.", spoken);
        Assert.DoesNotContain("svg", spoken, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Test that a link is read as its text and a picture is left out.
    /// </summary>
    [Fact]
    public void SpokenReplyText_ToSpeech_Links_AreReadAsTheirText()
    {
        // Arrange: a link and a picture
        const string markdown = "See the [Mermaid guide](https://mermaid.js.org/intro/) for more. ![chart](chart.png)";

        // Act: convert
        var spoken = SpokenReplyText.ToSpeech(markdown);

        // Assert: the link text is read and the address and the picture are not
        Assert.Equal("See the Mermaid guide for more.", spoken);
    }

    /// <summary>
    ///     Test that bare web addresses, tables, rules, HTML tags, and quote markers are left out, and the quoted words read.
    /// </summary>
    [Fact]
    public void SpokenReplyText_ToSpeech_UrlsTablesRulesAndHtml_AreLeftOut()
    {
        // Arrange: a bare address, a table, a rule, an HTML tag, and a quote
        const string markdown =
            "Read https://example.com/docs first.\n\n| Shape | Color |\n| --- | --- |\n| Box | Blue |\n\n---\n\n"
            + "A <b>bold</b> word.\n\n> Quoted advice here.";

        // Act: convert
        var spoken = SpokenReplyText.ToSpeech(markdown);

        // Assert: only the words remain
        Assert.Equal("Read first. A bold word. Quoted advice here.", spoken);
    }

    /// <summary>
    ///     Test that, as a reply streams in pieces, only finished sentences are released, each once, and the rest is
    ///     released when the reply ends.
    /// </summary>
    [Fact]
    public void SpokenReplyText_Append_StreamedPieces_ReleasesOnlyFinishedSentences()
    {
        // Arrange: a converter
        var converter = new SpokenReplyText();

        // Act: give a reply in small pieces
        var first = converter.Append("I made the ti");
        var second = converter.Append("tle larger. Then I col");
        var third = converter.Append("ored the box blue. And");
        var last = converter.Finish();

        // Assert: nothing until the first sentence ended, then each sentence once, and the tail at the end
        Assert.Empty(first);
        Assert.Equal(["I made the title larger."], second);
        Assert.Equal(["Then I colored the box blue."], third);
        Assert.Equal(["And."], last);
    }

    /// <summary>
    ///     Test that nothing after an open fence is read until the fence closes, and nothing inside it is read at all.
    /// </summary>
    [Fact]
    public void SpokenReplyText_Append_OpenFence_HoldsBackUntilClosedAndSpeaksNothingOfIt()
    {
        // Arrange: a converter
        var converter = new SpokenReplyText();

        // Act: stream a reply with a fence that closes later
        var before = converter.Append("Here is the code.\n```js\nconsole.log(\"Hi. There.\");\n");
        var inside = converter.Append("let x = 1. And more.\n");
        var closed = converter.Append("```\nDone now. ");
        var last = converter.Finish();

        // Assert: only the words outside the fence, each once
        Assert.Equal(["Here is the code."], before);
        Assert.Empty(inside);
        Assert.Equal(["Done now."], closed);
        Assert.Empty(last);

        // Act / Assert: a fence that never closes leaves out everything after it
        Assert.Equal("Intro.", SpokenReplyText.ToSpeech("Intro.\n```\ncode. More code."));
    }

    /// <summary>
    ///     Test that decimals, common abbreviations, and file names do not end a sentence.
    /// </summary>
    [Fact]
    public void SpokenReplyText_Append_DecimalsAbbreviationsAndFileNames_DoNotEndASentence()
    {
        // Arrange: a converter
        var converter = new SpokenReplyText();

        // Act: stream sentences with a decimal, an abbreviation, and a file name
        var released = converter.Append("The line is 2.5 points wide, e.g. thin enough. Next one");

        // Assert: one sentence, with the decimal and the abbreviation inside it
        Assert.Equal(["The line is 2.5 points wide, e.g. thin enough."], released);
        Assert.Equal(["Next one."], converter.Finish());
    }

    /// <summary>
    ///     Test that the unfinished sentence of a reply is released when the reply ends, with a period added.
    /// </summary>
    [Fact]
    public void SpokenReplyText_Finish_UnfinishedSentence_IsReleased()
    {
        // Arrange: a converter that holds an unfinished sentence
        var converter = new SpokenReplyText();
        converter.Append("All done");

        // Act: end the reply
        var rest = converter.Finish();

        // Assert: the sentence is released once, and the converter is empty afterwards
        Assert.Equal(["All done."], rest);
        Assert.Empty(converter.Finish());
    }

    /// <summary>
    ///     Test that a line that is still being written and does not start with a letter is held back, because it may turn
    ///     out to be a heading, a list item, a fence, or a table row.
    /// </summary>
    [Fact]
    public void SpokenReplyText_Append_LineNotStartingWithALetter_IsHeldUntilItEnds()
    {
        // Arrange: a converter
        var converter = new SpokenReplyText();

        // Act: stream a line that starts like a list item, then end it
        var partial = converter.Append("- First step is done. Second");
        var ended = converter.Append(" step\n");
        var last = converter.Finish();

        // Assert: nothing while the line could still change, then its sentences
        Assert.Empty(partial);
        Assert.Equal(["First step is done."], ended);
        Assert.Equal(["Second step."], last);
    }

    /// <summary>
    ///     Test that a missing text is refused.
    /// </summary>
    [Fact]
    public void SpokenReplyText_Append_Null_Throws()
    {
        // Arrange: a converter
        var converter = new SpokenReplyText();

        // Act / Assert: null is refused by both entry points
        Assert.Throws<ArgumentNullException>(() => converter.Append(null!));
        Assert.Throws<ArgumentNullException>(() => SpokenReplyText.ToSpeech(null!));
    }
}
