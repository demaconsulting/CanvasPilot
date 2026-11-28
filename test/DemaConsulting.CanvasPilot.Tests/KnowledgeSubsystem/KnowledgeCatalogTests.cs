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

using DemaConsulting.CanvasNet.Viewer.Help;
using DemaConsulting.CanvasPilot.AnnotationSubsystem;
using DemaConsulting.CanvasPilot.ComposerSubsystem;
using DemaConsulting.CanvasPilot.KnowledgeSubsystem;
using DemaConsulting.CanvasPilot.ProjectSubsystem;
using DemaConsulting.CanvasPilot.StyleSubsystem;
using DemaConsulting.HelpCards.Testing;

namespace DemaConsulting.CanvasPilot.Tests;

/// <summary>
///     Unit tests for <see cref="KnowledgeCatalog" />: the cards of CanvasPilot and of CanvasNet are valid together, the
///     cards that are only about the host program are left out and the others remain, and what the cards of CanvasPilot
///     say about the application is what the code says.
/// </summary>
public sealed class KnowledgeCatalogTests
{
    /// <summary>
    ///     Validates that the cards of CanvasPilot and of CanvasNet are valid together: links, examples, tags, and
    ///     structure.
    /// </summary>
    [Fact]
    public void KnowledgeCatalog_Default_CardsAreValid()
    {
        // Arrange / Act / Assert: the validator builds the composition and throws when a card is defective
        HelpCardValidator.AssertValid(builder => CanvasNetHelp.Configure(builder).AddSource(KnowledgeCatalog.CanvasPilotSource));
        Assert.NotNull(KnowledgeCatalog.Default.Find("canvaspilot"));
    }

    /// <summary>
    ///     Validates that the cards that are only about the host program are absent, and that the cards for formats and
    ///     for embedding pages and files remain, also those that carry the tag <c>hosting</c>.
    /// </summary>
    [Fact]
    public void KnowledgeCatalog_Default_HostOnlyCardsAreAbsentAndAllOtherCardsRemain()
    {
        // Arrange: the catalog of the application
        var catalog = KnowledgeCatalog.Default;

        // Act / Assert: every left-out card is hidden, and the cards that a drawing needs are offered
        Assert.All(KnowledgeCatalog.ExcludedCardIds, id => Assert.Null(catalog.Find(id)));
        Assert.DoesNotContain(catalog.Cards, card => KnowledgeCatalog.ExcludedCardIds.Contains(card.Id));
        Assert.All(["svg", "mermaid", "plantuml", "scad", "vega-lite", "composition", "pdf", "svg/embedding", "svg/framed-figure", "files"], id => Assert.NotNull(catalog.Find(id)));
    }

    /// <summary>
    ///     Validates that the cards below a card that is left out move up and that nothing offered names a card that is
    ///     left out.
    /// </summary>
    [Fact]
    public void KnowledgeCatalog_Default_VisibleCardsBelowAHiddenCardArePromotedToRoots()
    {
        // Arrange: the catalog, where the errors card is left out but its children are not
        var catalog = KnowledgeCatalog.Default;

        // Act
        var codes = catalog.Find("errors/codes");
        var nested = catalog.Find("svg/framed-figure");

        // Assert: the child of the hidden card has no parent and is a root; a card below a visible card keeps its parent;
        // no card relates to a card that is left out
        Assert.NotNull(codes);
        Assert.Null(codes.ParentId);
        Assert.Contains(codes, catalog.Roots);
        Assert.NotNull(nested);
        Assert.Equal("svg", nested.ParentId);
        Assert.DoesNotContain(nested, catalog.Roots);
        Assert.All(catalog.Cards, card => Assert.DoesNotContain(catalog.GetSeeAlso(card), c => KnowledgeCatalog.ExcludedCardIds.Contains(c.Id)));
    }

    /// <summary>
    ///     Validates that an identifier that is not the identifier of a card is refused, and so is a missing argument.
    /// </summary>
    [Fact]
    public void KnowledgeCatalog_Create_UnknownExcludedCardIdOrNullArguments_AreRefused()
    {
        // Arrange / Act / Assert
        Assert.Throws<ArgumentException>(() => KnowledgeCatalog.Create(KnowledgeCatalog.CanvasPilotSource, ["no/such/card"]));
        Assert.Throws<ArgumentNullException>(() => KnowledgeCatalog.Create(null!, []));
        Assert.Throws<ArgumentNullException>(() => KnowledgeCatalog.Create(KnowledgeCatalog.CanvasPilotSource, null!));
    }

    /// <summary>
    ///     Validates that the cards of CanvasPilot are one tree whose root is the card <c>canvaspilot</c>, and that the
    ///     card about style kits quotes the names that the code uses, so that the card and the code cannot drift apart.
    /// </summary>
    [Fact]
    public void KnowledgeCatalog_Default_CanvasPilotCardsAreOneTreeThatQuotesTheNamesThatTheCodeUses()
    {
        // Arrange: the catalog, the root of the cards of CanvasPilot, and the card about styles
        var catalog = KnowledgeCatalog.Default;
        var root = catalog.Find("canvaspilot");
        var layout = catalog.Find("canvaspilot/project-layout");
        var styles = catalog.Find("canvaspilot/styles");
        Assert.NotNull(root);
        Assert.NotNull(layout);
        Assert.NotNull(styles);

        // Act: the cards that belong to CanvasPilot
        var own = catalog.Cards.Where(c => c.Id == "canvaspilot" || c.Id.StartsWith("canvaspilot/", StringComparison.Ordinal)).ToList();

        // Assert: one root, every other card below it; the styles card quotes the tools, the folder, the style file, and the
        // sections of the guidance
        Assert.Contains(root, catalog.Roots);
        Assert.All(own.Where(c => c != root), c => Assert.Equal("canvaspilot", c.ParentId));
        Assert.Contains($"`{StyleTools.GetToolName}`", styles.Body, StringComparison.Ordinal);
        Assert.Contains($"`{StyleTools.CheckToolName}`", styles.Body, StringComparison.Ordinal);
        Assert.Contains($"`{StyleKitCatalog.ProjectFolderName}`", styles.Body, StringComparison.Ordinal);
        Assert.Contains($"`{StyleKitSerializer.FileName}`", styles.Body, StringComparison.Ordinal);
        Assert.Contains($"`{StyleKitSerializer.ExamplesFolderName}`", styles.Body, StringComparison.Ordinal);
        Assert.All(StyleGuidance.SectionNames, name => Assert.Contains($"`{name}`", styles.Body, StringComparison.Ordinal));
        Assert.Contains($"`{StyleKitCatalog.ProjectFolderName}/`", layout.Body, StringComparison.Ordinal);
        Assert.Contains($"`{StyleTools.GetToolName}` and `{StyleTools.CheckToolName}`", root.Body, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that the root card of CanvasPilot tells the assistant that the command-line tools and the host
    ///     program that cards mention are not available and which tools to use instead.
    /// </summary>
    [Fact]
    public void KnowledgeCatalog_Default_RootCardOfCanvasPilotSaysWhatTheAssistantCannotRun()
    {
        // Arrange: the root card of CanvasPilot
        var card = KnowledgeCatalog.Default.Find("canvaspilot")!;

        // Act / Assert: the card names the things that are not available and the tools to use
        Assert.Contains("command-line tools", card.Body, StringComparison.Ordinal);
        Assert.Contains("cannot run", card.Body, StringComparison.Ordinal);
        Assert.Contains($"`{KnowledgeTools.HelpToolName}`", card.Body, StringComparison.Ordinal);
        Assert.Contains("file tools", card.Body, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that the examples of CanvasPilot are the embedded files, in the card that names them.
    /// </summary>
    [Fact]
    public void KnowledgeCatalog_Default_CanvasPilotExamples_AreTheEmbeddedFiles()
    {
        // Arrange: the catalog of the application
        var catalog = KnowledgeCatalog.Default;

        // Act
        var composite = catalog.FindExamples("composite");
        var marks = catalog.FindExamples("mark-payload");

        // Assert: one example each, in its card, with the content of the embedded file
        Assert.Single(composite);
        Assert.Equal("canvaspilot/deliverables", composite[0].CardId);
        Assert.Contains("<svg", composite[0].Example.Content, StringComparison.Ordinal);
        Assert.Single(marks);
        Assert.Equal("canvaspilot/marks", marks[0].CardId);
        Assert.Equal("json", marks[0].Example.Language);
        Assert.Contains("\"note\"", marks[0].Example.Content, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that what the cards of CanvasPilot say about the application is what the code says.
    /// </summary>
    [Fact]
    public void KnowledgeCatalog_Default_CanvasPilotCards_AgreeWithTheApplication()
    {
        // Arrange: the cards that state facts that the code defines
        var catalog = KnowledgeCatalog.Default;
        var root = catalog.Find("canvaspilot")?.Body;
        var layout = catalog.Find("canvaspilot/project-layout")?.Body;
        var marks = catalog.Find("canvaspilot/marks")?.Body;
        Assert.NotNull(root);
        Assert.NotNull(layout);
        Assert.NotNull(marks);

        // Act / Assert: the project file extension, the data folder, the attachments folder, the mark kinds, and the
        // reference forms of the message are stated as the code has them
        Assert.Contains($"extension `{ProjectDocument.FileExtension}`", root.Replace("\n", " ", StringComparison.Ordinal));
        Assert.Contains($"hidden data folder named `{ProjectDocument.DataFolderName}`", root.Replace("\n", " ", StringComparison.Ordinal));
        Assert.Contains($"data folder named `{ProjectDocument.DataFolderName}`", layout.Replace("\n", " ", StringComparison.Ordinal));
        Assert.Contains($"`{AttachmentStore.AttachmentsFolderName}` folder", layout);
        Assert.All(Enum.GetNames<MarkKind>(), kind => Assert.Contains($"`{kind.ToLowerInvariant()}`", marks));
        Assert.Contains("`[Mark n]`", marks);
        Assert.Contains("`[Attachment n: name]`", marks);
    }
}
