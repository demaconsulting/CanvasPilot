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

using System.Text;
using System.Text.RegularExpressions;

namespace DemaConsulting.CanvasPilot.ChatSubsystem;

/// <summary>
///     Turns the Markdown text of a reply of the copilot, as it streams in, into sentences that can be read aloud: the
///     words only, with no Markdown symbols, no code, no links, and no file paths.
/// </summary>
/// <remarks>
///     <para>
///         <b>Blocks.</b> The text is read line by line with the block rules of <see cref="ReplyMarkdown" />: only complete
///         lines are classified. A fenced block of code is left out, and while a fence is open nothing after it is
///         spoken. A heading and a list item are each a sentence of their own, without their markers. A blank line ends a
///         paragraph. Table rows and rules are left out, and the marker of a quote is taken off.
///     </para>
///     <para>
///         <b>Sentences.</b> A sentence ends at <c>.</c>, <c>!</c>, or <c>?</c> that is followed by white space (after any
///         closing quote, parenthesis, or emphasis marker) and is not inside an open code span. A few common abbreviations
///         (<c>e.g.</c>, <c>i.e.</c>, <c>etc.</c>, and single letters) do not end a sentence, and decimals and file names
///         cannot, because their dot is not followed by white space. The end of a block also ends its last sentence. A
///         finished sentence on the last line, which is still being written, is released early only when the line starts
///         with a letter, because a line that starts otherwise may still turn out to be a fence, a heading, a list item,
///         or a table row.
///     </para>
///     <para>
///         <b>Words.</b> A link is read as its text and a picture is left out. Bold and italic keep their words. Code in a
///         line is read only when it is a plain word or phrase; anything with the characters of code or a path is left
///         out. Bare web addresses and file paths (a word with a slash or a backslash, or a name with a short extension
///         such as <c>chart.svg</c>) are left out, as are HTML tags and the symbols that are left over. A sentence that has
///         no letter or digit left is dropped. When in doubt, a word is left out rather than read as symbols.
///     </para>
///     <para>
///         An instance keeps the state of one reply and is not safe for concurrent use; <see cref="ToSpeech" /> holds no
///         state.
///     </para>
/// </remarks>
public sealed partial class SpokenReplyText
{
    /// <summary>
    ///     The fewest backticks that open or close a fenced block, as in <see cref="ReplyMarkdown" />.
    /// </summary>
    private const int MinimumFence = 3;

    /// <summary>
    ///     The deepest level of a heading, as in <see cref="ReplyMarkdown" />.
    /// </summary>
    private const int MaximumHeadingLevel = 6;

    /// <summary>
    ///     The most spaces that may come before a heading, as in <see cref="ReplyMarkdown" />.
    /// </summary>
    private const int MaximumHeadingIndent = 3;

    /// <summary>
    ///     The words, written without their final dot and in lower case, whose dot does not end a sentence.
    /// </summary>
    private static readonly HashSet<string> Abbreviations = new(StringComparer.Ordinal)
    {
        "e.g", "i.e", "etc", "vs", "mr", "mrs", "ms", "dr", "st", "approx", "cf", "fig",
    };

    /// <summary>
    ///     The characters that may close a sentence after its final mark: quotes, brackets, and emphasis markers.
    /// </summary>
    private static readonly char[] SentenceClosers = ['"', '\'', ')', ']', '*', '_', '\u201D', '\u2019'];

    /// <summary>
    ///     The punctuation that may surround a word without being part of it.
    /// </summary>
    private static readonly char[] TokenPunctuation = ['.', ',', ';', ':', '!', '?', '(', ')', '"', '\'', '\u201C', '\u201D'];
    /// <summary>
    ///     The sentences of the reply that were finished by the latest call.
    /// </summary>
    private readonly List<string> _released = [];

    /// <summary>
    ///     The text of the last line, which has not ended yet.
    /// </summary>
    private readonly StringBuilder _line = new();

    /// <summary>
    ///     The Markdown text of the paragraph, item, or heading that is being read, without the sentences already
    ///     released.
    /// </summary>
    private readonly StringBuilder _block = new();

    /// <summary>
    ///     How many characters of the last line were already moved to <see cref="_block" /> by an early release.
    /// </summary>
    private int _lineConsumed;

    /// <summary>
    ///     Whether a fenced block of code is open.
    /// </summary>
    private bool _inFence;

    /// <summary>
    ///     The number of backticks of the open fence.
    /// </summary>
    private int _fenceLength;

    /// <summary>
    ///     Converts the whole Markdown text of a reply into the words to read aloud.
    /// </summary>
    /// <param name="markdown">The Markdown text.</param>
    /// <returns>The sentences joined by a space; an empty string when nothing is left to read.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="markdown" /> is <see langword="null" />.</exception>
    public static string ToSpeech(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);

        var converter = new SpokenReplyText();
        return string.Join(' ', converter.Append(markdown).Concat(converter.Finish()));
    }

    /// <summary>
    ///     Adds the next piece of the reply and returns the sentences that it finished. A sentence is returned once; text
    ///     that may still change its meaning (an unfinished sentence, or anything after a fence that is not closed yet) is
    ///     held back.
    /// </summary>
    /// <param name="markdownPiece">The next piece of the Markdown text, in the order it was written.</param>
    /// <returns>The newly finished sentences, in order; empty when none was finished.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="markdownPiece" /> is <see langword="null" />.</exception>
    public IReadOnlyList<string> Append(string markdownPiece)
    {
        ArgumentNullException.ThrowIfNull(markdownPiece);

        // Step 1: every complete line is read with the block rules
        foreach (var c in markdownPiece)
        {
            if (c == '\n')
            {
                ReadLine(_line.ToString().TrimEnd('\r'));
                _line.Clear();
                _lineConsumed = 0;
            }
            else
            {
                _line.Append(c);
            }
        }

        // Step 2: the sentences that the last line already finished are released when the line cannot become anything
        // but text
        ReleaseFromLastLine();
        return TakeReleased();
    }

    /// <summary>
    ///     Ends the reply and returns what it still holds: the last line and the unfinished sentence. Anything after a
    ///     fence that was never closed is code and is left out. The converter can then be used for a new reply.
    /// </summary>
    /// <returns>The remaining sentences, in order; empty when nothing is left to read.</returns>
    public IReadOnlyList<string> Finish()
    {
        if (_line.Length > 0)
        {
            ReadLine(_line.ToString().TrimEnd('\r'));
            _line.Clear();
            _lineConsumed = 0;
        }

        if (_inFence)
        {
            _block.Clear();
            _inFence = false;
        }

        FlushBlock();
        return TakeReleased();
    }

    /// <summary>
    ///     Reads one complete line: it continues the block, starts a new one, or is left out.
    /// </summary>
    /// <param name="line">The line without its line break.</param>
    private void ReadLine(string line)
    {
        // A line whose start was already released can only be text: the rest of it continues the block
        if (_lineConsumed > 0)
        {
            _block.Append(line.AsSpan(Math.Min(_lineConsumed, line.Length)));
            ExtractSentences(lineEnded: true);
            return;
        }

        // Inside a fence everything is code, up to the closing fence
        if (_inFence)
        {
            var closing = line.Trim();
            if (closing.Length >= _fenceLength && closing.All(c => c == '`'))
            {
                _inFence = false;
            }

            return;
        }

        var text = line.Trim();
        if (text.Length == 0)
        {
            FlushBlock();
        }
        else if (TryReadFence(text, out var fence))
        {
            FlushBlock();
            _inFence = true;
            _fenceLength = fence;
        }
        else if (TryReadHeading(line, out var heading))
        {
            FlushBlock();
            _block.Append(heading);
            FlushBlock();
        }
        else if (text[0] == '|' || IsRule(text))
        {
            // Tables and rules have nothing to read
            FlushBlock();
        }
        else if (text[0] == '>')
        {
            // A quote is read as text without its marker
            var quoted = text.TrimStart('>', ' ');
            if (quoted.Length == 0)
            {
                FlushBlock();
            }
            else
            {
                AppendToBlock(quoted, lineEnded: true);
            }
        }
        else if (TryReadListItem(text, out var item))
        {
            FlushBlock();
            AppendToBlock(item, lineEnded: true);
        }
        else
        {
            AppendToBlock(text, lineEnded: true);
        }
    }

    /// <summary>
    ///     Moves the last line to the block and releases the sentences it finished, when the line starts with a letter and
    ///     so can only be text.
    /// </summary>
    private void ReleaseFromLastLine()
    {
        if (_inFence || _line.Length <= _lineConsumed)
        {
            return;
        }

        if (_lineConsumed == 0)
        {
            var line = _line.ToString();
            var start = line.TrimStart();
            if (start.Length == 0 || !char.IsLetter(start[0]))
            {
                return;
            }

            AppendToBlock(start.TrimEnd('\r'), lineEnded: false);
        }
        else
        {
            _block.Append(_line.ToString(_lineConsumed, _line.Length - _lineConsumed).TrimEnd('\r'));
            ExtractSentences(lineEnded: false);
        }

        _lineConsumed = _line.Length;
    }

    /// <summary>
    ///     Adds a line of text to the block, with a space between lines, and releases the sentences it finished.
    /// </summary>
    /// <param name="text">The text of the line.</param>
    /// <param name="lineEnded">Whether the line has ended, so that a mark at its end ends a sentence.</param>
    private void AppendToBlock(string text, bool lineEnded)
    {
        if (_block.Length > 0)
        {
            _block.Append(' ');
        }

        _block.Append(text);
        ExtractSentences(lineEnded);
    }

    /// <summary>
    ///     Releases every finished sentence at the start of the block and keeps the rest.
    /// </summary>
    /// <param name="lineEnded">
    ///     Whether the block ends with a complete line, so that a mark at its very end ends a sentence; while the line is
    ///     still being written the mark may be part of a number or a file name.
    /// </param>
    private void ExtractSentences(bool lineEnded)
    {
        while (true)
        {
            var text = _block.ToString();
            var end = FindSentenceEnd(text, lineEnded);
            if (end < 0)
            {
                return;
            }

            Release(text[..end]);
            _block.Clear();
            _block.Append(text[end..].TrimStart());
        }
    }

    /// <summary>
    ///     Releases the whole block as the end of its last sentence, which gets a period when it has no closing mark, so
    ///     that the voice pauses after a heading or a list item.
    /// </summary>
    private void FlushBlock()
    {
        if (_block.Length == 0)
        {
            return;
        }

        var text = _block.ToString();
        _block.Clear();
        var spoken = ToWords(text);
        if (spoken.Length == 0)
        {
            return;
        }

        _released.Add(spoken[^1] is '.' or '!' or '?' or ':' or ';' ? spoken : $"{spoken}.");
    }

    /// <summary>
    ///     Converts one finished sentence to words and keeps it unless nothing is left to read.
    /// </summary>
    /// <param name="markdown">The Markdown text of the sentence.</param>
    private void Release(string markdown)
    {
        var spoken = ToWords(markdown);
        if (spoken.Length > 0)
        {
            _released.Add(spoken);
        }
    }

    /// <summary>
    ///     Returns the released sentences and forgets them.
    /// </summary>
    /// <returns>The sentences.</returns>
    private string[] TakeReleased()
    {
        var sentences = _released.ToArray();
        _released.Clear();
        return sentences;
    }

    /// <summary>
    ///     Finds where the first finished sentence of a text ends.
    /// </summary>
    /// <param name="text">The Markdown text.</param>
    /// <param name="endIsBoundary">Whether the end of the text counts as white space after a mark.</param>
    /// <returns>The position after the sentence and its closing characters, or -1 when no sentence is finished.</returns>
    private static int FindSentenceEnd(string text, bool endIsBoundary)
    {
        var inCode = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '`')
            {
                inCode = !inCode;
                continue;
            }

            if (inCode || c is not ('.' or '!' or '?'))
            {
                continue;
            }

            // The mark may be followed by closing quotes, brackets, or emphasis markers, and then must be followed by
            // white space; at the end of a line that is still being written the sentence may still go on
            var after = i + 1;
            while (after < text.Length && SentenceClosers.Contains(text[after]))
            {
                after++;
            }

            if (after >= text.Length ? !endIsBoundary : !char.IsWhiteSpace(text[after]))
            {
                continue;
            }

            if (c == '.' && IsAbbreviation(text, i))
            {
                continue;
            }

            return after;
        }

        return -1;
    }

    /// <summary>
    ///     Tells whether the dot at a position ends an abbreviation, such as <c>e.g.</c> or an initial, and not a sentence.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="dot">The position of the dot.</param>
    /// <returns><see langword="true" /> when the word before the dot is an abbreviation.</returns>
    private static bool IsAbbreviation(string text, int dot)
    {
        var start = dot;
        while (start > 0 && (char.IsLetter(text[start - 1]) || text[start - 1] == '.'))
        {
            start--;
        }

        var word = text[start..dot].ToLowerInvariant();
        return word.Length == 1 || Abbreviations.Contains(word);
    }

    /// <summary>
    ///     Converts the Markdown text of a sentence or a block to the words to read aloud.
    /// </summary>
    /// <param name="markdown">The Markdown text, on one line.</param>
    /// <returns>The words, with single spaces and no space before punctuation; empty when nothing is left to read.</returns>
    private static string ToWords(string markdown)
    {
        // Step 1: pictures are left out, links are read as their text, and HTML tags are removed
        var text = ImagePattern().Replace(markdown, " ");
        text = LinkPattern().Replace(text, "$1");
        text = HtmlTagPattern().Replace(text, " ");

        // Step 2: the inline Markdown is read with the reader of the transcript: bold and italic keep their words, and
        // code is kept only when it is a plain word or phrase
        var words = new StringBuilder();
        foreach (var block in ReplyMarkdown.Parse(text))
        {
            var spans = block switch
            {
                ParagraphBlock paragraph => paragraph.Spans,
                HeadingBlock heading => heading.Spans,
                ListItemBlock item => item.Spans,
                _ => [],
            };

            foreach (var span in spans)
            {
                if (span.Style != MarkdownSpanStyle.Code || PlainPhrasePattern().IsMatch(span.Text))
                {
                    words.Append(span.Text);
                }
                else
                {
                    words.Append(' ');
                }
            }

            words.Append(' ');
        }

        // Step 3: web addresses and file paths are left out, then the symbols that are left over
        text = TokenPattern().Replace(words.ToString(), match => IsAddressOrPath(match.Value) ? StripCore(match.Value) : match.Value);
        text = SymbolPattern().Replace(text, " ");

        // Step 4: single spaces, no space before punctuation, and nothing when no word is left
        text = SpacePattern().Replace(text, " ").Trim();
        text = SpaceBeforePunctuationPattern().Replace(text, "$1");
        text = EmptyBracketsPattern().Replace(text, string.Empty);
        text = SpacePattern().Replace(text, " ").Trim().TrimStart('.', ',', ';', ':', '!', '?', ' ');
        return text.Any(char.IsLetterOrDigit) ? text : string.Empty;
    }

    /// <summary>
    ///     Tells whether a word, without the punctuation around it, is a web address or a file path.
    /// </summary>
    /// <param name="token">The word with its punctuation.</param>
    /// <returns><see langword="true" /> when the word is to be left out.</returns>
    private static bool IsAddressOrPath(string token)
    {
        var core = token.Trim(TokenPunctuation);
        if (core.Length == 0)
        {
            return false;
        }

        if (core.Contains('/', StringComparison.Ordinal) || core.Contains('\\', StringComparison.Ordinal)
            || core.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return FileNamePattern().IsMatch(core) && !Abbreviations.Contains(core.ToLowerInvariant().TrimEnd('.'));
    }

    /// <summary>
    ///     Leaves only the punctuation around a word that is left out, so that the sentence keeps its end.
    /// </summary>
    /// <param name="token">The word with its punctuation.</param>
    /// <returns>The punctuation before and after the word.</returns>
    private static string StripCore(string token)
    {
        var start = 0;
        while (start < token.Length && TokenPunctuation.Contains(token[start]))
        {
            start++;
        }

        var end = token.Length;
        while (end > start && TokenPunctuation.Contains(token[end - 1]))
        {
            end--;
        }

        // A dot right after a path ends the sentence; one inside the leading punctuation is part of the path
        return token[..start].Replace(".", string.Empty, StringComparison.Ordinal) + " " + token[end..];
    }


    /// <summary>
    ///     Reads the opening line of a fenced block.
    /// </summary>
    /// <param name="text">The line without the white space around it.</param>
    /// <param name="fence">The number of backticks of the fence.</param>
    /// <returns><see langword="true" /> when the line opens a fenced block.</returns>
    private static bool TryReadFence(string text, out int fence)
    {
        fence = 0;
        while (fence < text.Length && text[fence] == '`')
        {
            fence++;
        }

        // A line with a backtick after the fence is code in a paragraph, not a fence
        return fence >= MinimumFence && !text[fence..].Contains('`', StringComparison.Ordinal);
    }

    /// <summary>
    ///     Reads a heading: up to three spaces, one to six <c>#</c>, and then a space or the end.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="heading">The text of the heading.</param>
    /// <returns><see langword="true" /> when the line is a heading.</returns>
    private static bool TryReadHeading(string line, out string heading)
    {
        heading = string.Empty;
        var trimmed = line.TrimStart();
        var level = 0;
        while (level < trimmed.Length && trimmed[level] == '#')
        {
            level++;
        }

        if (line.Length - trimmed.Length > MaximumHeadingIndent
            || level is < 1 or > MaximumHeadingLevel
            || (trimmed.Length > level && !char.IsWhiteSpace(trimmed[level])))
        {
            return false;
        }

        heading = trimmed[level..].Trim().TrimEnd('#').Trim();
        return true;
    }

    /// <summary>
    ///     Reads the start of a list item: <c>-</c>, <c>*</c>, <c>+</c>, or a number with <c>.</c> or <c>)</c>, then white
    ///     space and some text.
    /// </summary>
    /// <param name="text">The line without the white space around it.</param>
    /// <param name="item">The text after the marker.</param>
    /// <returns><see langword="true" /> when the line starts a list item.</returns>
    private static bool TryReadListItem(string text, out string item)
    {
        item = string.Empty;
        var match = ListItemPattern().Match(text);
        if (!match.Success)
        {
            return false;
        }

        item = match.Groups["text"].Value.Trim();
        return item.Length > 0;
    }

    /// <summary>
    ///     Tells whether a line is a rule: three or more of the same <c>-</c>, <c>*</c>, or <c>_</c>, with optional spaces.
    /// </summary>
    /// <param name="text">The line without the white space around it.</param>
    /// <returns><see langword="true" /> when the line is a rule.</returns>
    private static bool IsRule(string text)
    {
        var marks = text.Replace(" ", string.Empty, StringComparison.Ordinal);
        return marks.Length >= 3 && marks[0] is '-' or '*' or '_' or '=' && marks.All(c => c == marks[0]);
    }

    /// <summary>
    ///     Matches a picture: <c>![text](address)</c>.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"!\[[^\]]*\]\([^)]*\)", RegexOptions.CultureInvariant)]
    private static partial Regex ImagePattern();

    /// <summary>
    ///     Matches a link, <c>[text](address)</c>, and captures its text.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"\[([^\]]+)\]\([^)]*\)", RegexOptions.CultureInvariant)]
    private static partial Regex LinkPattern();

    /// <summary>
    ///     Matches an HTML tag.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"</?[A-Za-z][^<>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex HtmlTagPattern();

    /// <summary>
    ///     Matches code that is a plain word or phrase: letters, digits, spaces, hyphens, and apostrophes.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"^[\p{L}\p{N}][\p{L}\p{N} '\-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex PlainPhrasePattern();

    /// <summary>
    ///     Matches a word: a run of characters that are not white space.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"\S+", RegexOptions.CultureInvariant)]
    private static partial Regex TokenPattern();

    /// <summary>
    ///     Matches a file name: a name, a dot, and an extension of two to five letters and digits with at least one letter.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"^[\w\-]+(\.[\w\-]+)*\.(?=[A-Za-z0-9]*[A-Za-z])[A-Za-z0-9]{2,5}$", RegexOptions.CultureInvariant)]
    private static partial Regex FileNamePattern();

    /// <summary>
    ///     Matches the symbols that are not read: emphasis, code, heading, quote, table, bracket, and tilde marks.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"[*_`#>|\[\]<~{}\\]", RegexOptions.CultureInvariant)]
    private static partial Regex SymbolPattern();

    /// <summary>
    ///     Matches a run of white space.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex SpacePattern();

    /// <summary>
    ///     Matches white space before punctuation, and captures the punctuation.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"\s+([.,;:!?)])", RegexOptions.CultureInvariant)]
    private static partial Regex SpaceBeforePunctuationPattern();

    /// <summary>
    ///     Matches brackets that are left with nothing in them.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"\(\s*\)", RegexOptions.CultureInvariant)]
    private static partial Regex EmptyBracketsPattern();

    /// <summary>
    ///     Matches the start of a list item and captures its text.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"^(?:[-*+]|\d{1,9}[.)])\s+(?<text>.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex ListItemPattern();
}
