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

using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Integration;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.HelpCards.Presentation;
using DemaConsulting.HelpCards.Testing;

namespace OtsSoftwareTests;

/// <summary>
///     Self-validation tests for the DemaConsulting.HelpCards off-the-shelf software item: the library that holds the
///     help cards of the drawing assistant as a catalog, checks the cards, and answers the tool of the assistant. They
///     use a small source of cards the same way the application uses its own.
/// </summary>
public class HelpCardsTests
{
    /// <summary>
    ///     The files of a small source: a root card with an example, a card below it, and a card to leave out.
    /// </summary>
    private static readonly Dictionary<string, string> Files = new()
    {
        ["_source.md"] = "---\nname: demo\nschema: 2\n---\n",
        ["alpha.md"] = "---\ntitle: Alpha\nsummary: The alpha card.\nsee-also:\n  - alpha/beta\n  - gamma\nexamples:\n  - name: sample\n    kind: snippet\n    language: json\n    file: sample.json\n    description: A sample.\n---\nAlpha body, see [[gamma]].\n",
        ["alpha/beta.md"] = "---\ntitle: Beta\nsummary: The beta card below alpha.\n---\nBeta body.\n",
        ["gamma.md"] = "---\ntitle: Gamma\nsummary: The gamma card.\n---\nGamma body.\n",
        ["sample.json"] = "{ \"a\": 1 }\n"
    };

    /// <summary>
    ///     Test that a catalog is built from a source, that a card is left out by identifier with its children moved up
    ///     and links to it written as its title, and that an unknown identifier is refused.
    /// </summary>
    [Fact]
    public void HelpCards_Catalog_LeavesCardsOutByIdentifierAndKeepsTheRestConsistent()
    {
        // Arrange: the catalog of the small source
        var catalog = HelpCatalog.Create(builder => builder.AddSource(HelpSource.FromFiles(Files)));

        // Act: leave out the card above another card
        var reduced = catalog.Without(["alpha"]);
        var unknown = Record.Exception(() => catalog.Without(["missing"]));

        // Assert: the card is gone, the card below it is a root, nothing relates to the card, and the unknown id is refused
        Assert.NotNull(catalog.Find("alpha/beta"));
        Assert.Null(reduced.Find("alpha"));
        Assert.Contains(reduced.Roots, card => card.Id == "alpha/beta");
        Assert.DoesNotContain("alpha", reduced.Cards.SelectMany(card => card.SeeAlsoIds));
        Assert.IsType<ArgumentException>(unknown);
    }

    /// <summary>
    ///     Test that the validator accepts well-formed cards and reports a card with a link to a card that does not
    ///     exist.
    /// </summary>
    [Fact]
    public void HelpCards_Validator_AcceptsGoodCardsAndReportsABrokenLink()
    {
        // Arrange: the same source with one link that leads nowhere
        var broken = new Dictionary<string, string>(Files) { ["gamma.md"] = "---\ntitle: Gamma\nsummary: The gamma card.\n---\nSee [[nowhere]].\n" };

        // Act
        var good = Record.Exception(() => HelpCardValidator.AssertValid(HelpSource.FromFiles(Files)));
        var problems = HelpCardValidator.Validate(HelpSource.FromFiles(broken));

        // Assert: the good source passes and the broken one has a problem
        Assert.Null(good);
        Assert.NotEmpty(problems);
    }

    /// <summary>
    ///     Test that the agent tool answers the index, a card, an example, and a search from a catalog, and answers
    ///     arguments that are not JSON with a message instead of throwing.
    /// </summary>
    [Fact]
    public void HelpCards_AgentTool_AnswersIndexCardExampleAndSearchAndNeverThrows()
    {
        // Arrange: a tool over the catalog of the small source
        var catalog = HelpCatalog.Create(builder => builder.AddSource(HelpSource.FromFiles(Files)));
        var tool = HelpAgentTool.Create(catalog, new HelpAgentToolOptions { Name = "sample_help" });

        // Act
        var index = tool.Invoke("{}");
        var card = tool.Invoke("{\"topic\":\"alpha\"}");
        var example = tool.Invoke("{\"example\":\"sample\"}");
        var search = tool.Invoke("{\"query\":\"gamma\"}");
        var bad = tool.Invoke("not json");

        // Assert: each answer is about what was asked, and the mistake is answered
        Assert.Equal("sample_help", tool.Name);
        Assert.Contains("alpha", index, StringComparison.Ordinal);
        Assert.Contains("Alpha body", card, StringComparison.Ordinal);
        Assert.Contains("\"a\": 1", example, StringComparison.Ordinal);
        Assert.Contains("gamma", search, StringComparison.Ordinal);
        Assert.Contains("not valid JSON", bad, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a card longer than the output limit is answered in parts that each fit the limit, and that following
    ///     the next offset each part advertises returns the whole answer, every paragraph of the card exactly once and in
    ///     order.
    /// </summary>
    [Fact]
    public void HelpCards_AgentTool_LongCard_PagesWithinTheLimitAndReturnsTheWholeCardOnce()
    {
        // Arrange: a card of 80 numbered paragraphs (about 6,000 characters), a tool with the smallest limit, and the
        // full answer from a tool whose limit the card does not reach
        const int MaxOutputChars = 1000;
        const int ParagraphCount = 80;
        var paragraphs = Enumerable.Range(1, ParagraphCount)
            .Select(number => $"Paragraph P{number:D3}Q of the long card, written to fill one line of the answer.")
            .ToList();
        var files = new Dictionary<string, string>
        {
            ["_source.md"] = "---\nname: demo\nschema: 2\n---\n",
            ["long.md"] = "---\ntitle: Long\nsummary: A card longer than the output limit.\n---\n" + string.Join("\n\n", paragraphs) + "\n"
        };
        var catalog = HelpCatalog.Create(builder => builder.AddSource(HelpSource.FromFiles(files)));
        var tool = HelpAgentTool.Create(catalog, new HelpAgentToolOptions { Name = "sample_help", MaxOutputChars = MaxOutputChars });
        var full = HelpAgentTool.Create(catalog, new HelpAgentToolOptions { Name = "sample_help", MaxOutputChars = 200_000 })
            .InvokeResult("{\"topic\":\"long\"}");

        // Act: read the card from the start, then with each next offset until there is none
        var parts = new List<(int Offset, HelpAgentResult Result)>();
        int? offset = 0;
        while (offset is not null && parts.Count <= ParagraphCount)
        {
            var arguments = offset == 0 ? "{\"topic\":\"long\"}" : $"{{\"topic\":\"long\",\"offset\":{offset}}}";
            var result = tool.InvokeResult(arguments);
            parts.Add((offset.Value, result));
            offset = result.NextOffset;
        }

        // Assert: the full answer is longer than the limit, so it came in several parts that each fit the limit,
        // advertise the offset they report, and hold the slice of the full answer from their offset to the next one
        Assert.False(full.IsError);
        Assert.Null(full.NextOffset);
        Assert.True(full.Text.Length > MaxOutputChars);
        Assert.True(parts.Count > 1);
        Assert.Null(offset);
        for (var index = 0; index < parts.Count; index++)
        {
            var (start, result) = parts[index];
            var end = result.NextOffset ?? full.Text.Length;
            Assert.False(result.IsError);
            Assert.True(result.Text.Length <= MaxOutputChars, $"Part {index} has {result.Text.Length} characters.");
            Assert.True(end > start, $"Part {index} does not advance.");
            Assert.Contains(full.Text[start..end].TrimEnd('\n'), result.Text, StringComparison.Ordinal);
            if (result.NextOffset is { } next)
            {
                Assert.Contains($"\"offset\":{next}", result.Text, StringComparison.Ordinal);
            }
        }

        // Assert: every paragraph of the card is in exactly one part, and the parts give them in order
        var read = string.Concat(parts.Select(part => part.Result.Text));
        var positions = paragraphs.Select(paragraph => read.IndexOf(paragraph, StringComparison.Ordinal)).ToList();
        Assert.All(paragraphs, paragraph => Assert.Equal(1, CountOf(read, paragraph)));
        Assert.Equal(positions.Order().ToList(), positions);
    }

    /// <summary>
    ///     Test that the index is rendered as Markdown and that a limit on the depth gives a shorter index.
    /// </summary>
    [Fact]
    public void HelpCards_RenderIndex_LimitsTheDepth()
    {
        // Arrange
        var catalog = HelpCatalog.Create(builder => builder.AddSource(HelpSource.FromFiles(Files)));
        var options = new HelpRenderOptions { Format = HelpFormat.Markdown };

        // Act
        var top = catalog.RenderIndex(options, 0);
        var full = catalog.RenderIndex(options, int.MaxValue);

        // Assert: the top level has the roots only
        Assert.Contains("alpha", top, StringComparison.Ordinal);
        Assert.DoesNotContain("alpha/beta", top, StringComparison.Ordinal);
        Assert.Contains("alpha/beta", full, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Counts the places where a text occurs in another text.
    /// </summary>
    /// <param name="text">The text to search.</param>
    /// <param name="value">The text to count.</param>
    /// <returns>The number of places, counting places that do not overlap.</returns>
    private static int CountOf(string text, string value)
    {
        var count = 0;
        for (var index = text.IndexOf(value, StringComparison.Ordinal); index >= 0; index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
