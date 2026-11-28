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

using System.Text.Json;
using DemaConsulting.CanvasPilot.KnowledgeSubsystem;

namespace DemaConsulting.CanvasPilot.Tests;

/// <summary>
///     Subsystem tests for the knowledge subsystem: the catalog of the drawing cards of CanvasNet and the cards of
///     CanvasPilot, the search over it, and the tool that gives it to an assistant, composed as the application composes
///     them.
/// </summary>
public sealed class KnowledgeSubsystemTests
{
    /// <summary>
    ///     Validates that the catalog of the application offers the cards of CanvasNet for drawing, the cards of
    ///     CanvasPilot for working in a project, and nothing that is only about the host program.
    /// </summary>
    [Fact]
    public void KnowledgeSubsystem_Default_OffersDrawingCardsOfCanvasNetAndCanvasPilotWithoutHostOnlyCards()
    {
        // Arrange: the catalog of the application
        var catalog = KnowledgeCatalog.Default;
        var ids = catalog.Cards.Select(c => c.Id).ToList();

        // Act
        var roots = catalog.Roots.Select(c => c.Id).ToList();

        // Assert: a card for every drawing format, the cards for embedding pages, rasters, files, views, and params, the
        // cards of CanvasPilot, and no card that is only about the host program
        Assert.All(new[] { "svg", "mermaid", "plantuml", "scad", "vega-lite", "composition", "canvaspilot" }, id => Assert.Contains(id, roots));
        Assert.Contains("canvaspilot/marks", ids);
        Assert.All(
            new[] { "files", "pdf", "pptx", "vsdx", "raster", "scad/views", "vega-lite/params" },
            id => Assert.Contains(id, ids));
        Assert.DoesNotContain("svg/options", ids);
        Assert.DoesNotContain("svg/flatten", ids);
        Assert.DoesNotContain("errors", ids);
    }

    /// <summary>
    ///     Validates that the catalog of the application is one shared value, read from several threads at the same time.
    /// </summary>
    [Fact]
    public async Task KnowledgeSubsystem_Default_IsOneSharedCatalogReadableFromManyThreads()
    {
        // Arrange: many readers
        var readers = Enumerable.Range(0, 8)
            .Select(_ => Task.Run(() => KnowledgeCatalog.Default))
            .ToArray();

        // Act
        var catalogs = await Task.WhenAll(readers);

        // Assert: every reader got the same catalog
        Assert.All(catalogs, c => Assert.Same(KnowledgeCatalog.Default, c));
    }

    /// <summary>
    ///     Validates that the search finds, in the catalog of the application, the cards that answer the questions of a
    ///     user and of an assistant, with the cards of CanvasPilot among them, and finds nothing for words that no card
    ///     has.
    /// </summary>
    [Fact]
    public void KnowledgeSubsystem_Search_QuestionsAboutDrawing_FindTheCardsThatAnswerThem()
    {
        // Arrange: the catalog of the application
        var catalog = KnowledgeCatalog.Default;

        // Act
        var gantt = catalog.Search("gantt chart");
        var marks = catalog.Search("how do I read the marks of a message");
        var layout = catalog.Search("project folder layout");
        var nothing = catalog.Search("xylophone");

        // Assert: the card of the format, the cards of CanvasPilot, and an empty answer
        Assert.Equal("mermaid/gantt", gantt[0].Id);
        Assert.Contains(marks, r => r.Id == "canvaspilot/marks");
        Assert.Equal("canvaspilot/project-layout", layout[0].Id);
        Assert.Empty(nothing);
    }

    /// <summary>
    ///     Validates that the tool of the application answers from the catalog of the application, called as an assistant
    ///     calls it with a JSON text: the index, a card of CanvasPilot, an example, and a search; and that it answers text
    ///     that is not JSON with a message.
    /// </summary>
    [Fact]
    public void KnowledgeSubsystem_Tools_HelpTool_AnswersFromTheApplicationCatalog()
    {
        // Arrange: the tool of the application
        var catalog = KnowledgeCatalog.Default;
        var tool = Assert.Single(KnowledgeTools.CreateAll(catalog));

        // Act
        var index = tool.Invoke("{}");
        var layout = tool.Invoke("""{"topic":"canvaspilot/project-layout"}""");
        var example = tool.Invoke(JsonSerializer.Serialize(new { example = "mark-payload" }));
        var search = tool.Invoke("""{"query":"gantt chart"}""");
        var broken = tool.Invoke("this is not JSON");

        // Assert: each answer is the text of the cards it is about, and a mistake is answered, not thrown
        Assert.Equal("canvasnet_help", tool.Name);
        Assert.Contains("canvaspilot", index, StringComparison.Ordinal);
        Assert.Contains(catalog.Find("canvaspilot/project-layout")!.Title, layout, StringComparison.Ordinal);
        Assert.Contains("\"note\"", example, StringComparison.Ordinal);
        Assert.Contains("mermaid/gantt", search, StringComparison.Ordinal);
        Assert.Contains("not valid JSON", broken, StringComparison.Ordinal);
    }
}
