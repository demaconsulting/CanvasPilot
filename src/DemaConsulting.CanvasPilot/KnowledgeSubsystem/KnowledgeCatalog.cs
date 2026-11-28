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
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Composition;
using DemaConsulting.HelpCards.Loading;

namespace DemaConsulting.CanvasPilot.KnowledgeSubsystem;

/// <summary>
///     The drawing knowledge of CanvasPilot: the help cards of CanvasNet that tell how to write each drawing format and
///     how to compose pictures, without the few cards that are only about the program that hosts CanvasNet, together
///     with the cards of CanvasPilot itself about working in a project.
/// </summary>
/// <remarks>
///     <para>
///         The knowledge is a DemaConsulting.HelpCards catalog. The source of CanvasPilot (the cards embedded from the
///         <c>Help</c> folder of this assembly) imports the source of CanvasNet, so its cards can link to the CanvasNet
///         cards, and both are added flat to one catalog. The cards of <see cref="ExcludedCardIds" /> are then left out
///         of the catalog that is offered, by identifier and not by a tag, because the tag <c>hosting</c> of CanvasNet
///         is also on cards that a drawing needs (the formats that are embedded as pages, the file references, and the
///         fragments that set a view or a param). HelpCards keeps what is left consistent: a card below a card that is
///         left out moves up to the nearest card that is offered, a link to a card that is left out is written as its
///         title, and the see-also list names offered cards only. The catalog is immutable once built and safe for
///         concurrent use.
///     </para>
/// </remarks>
public static class KnowledgeCatalog
{
    /// <summary>
    ///     The lazily built catalog of the application.
    /// </summary>
    private static readonly Lazy<HelpCatalog> DefaultCatalog = new(CreateDefault);

    /// <summary>
    ///     Gets the identifiers of the CanvasNet cards that are left out, which are only about what the program that hosts
    ///     CanvasNet controls: the options of a render in the host's code, strict mode and the exceptions of a failure,
    ///     and flattening a drawing for other SVG readers.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         CanvasPilot is that program: it renders the drawings itself, and the assistant writes files and cannot call
    ///         those operations, so the cards would only take room in the prompt. The other cards of CanvasNet that carry
    ///         the tag <c>hosting</c> are offered, because they tell how a drawing embeds a page of a document, a raster
    ///         picture, or a file, and how a link sets a view or a param. The rationale of each identifier is in the design
    ///         of this unit.
    ///     </para>
    /// </remarks>
    public static IReadOnlyList<string> ExcludedCardIds { get; } = Array.AsReadOnly(
    [
        "errors",
        "mermaid/options",
        "plantuml/options",
        "scad/options",
        "svg/flatten",
        "svg/options",
        "vega-lite/options"
    ]);

    /// <summary>
    ///     Gets the source of the cards of CanvasPilot: the cards embedded in this assembly, which import the cards of
    ///     CanvasNet.
    /// </summary>
    public static HelpSource CanvasPilotSource { get; } = HelpSource.FromAssembly(typeof(KnowledgeCatalog).Assembly)
        .Imports(CanvasNetHelp.Source);

    /// <summary>
    ///     Gets the catalog of the application: the cards of CanvasNet and of CanvasPilot, without the excluded ones. It is
    ///     built on first use, once, and shared.
    /// </summary>
    /// <exception cref="HelpCatalogException">Thrown when an embedded card is malformed; the message names the file.</exception>
    public static HelpCatalog Default => DefaultCatalog.Value;

    /// <summary>
    ///     Creates a catalog from the cards of CanvasNet, a source that imports them, and a list of cards to leave out.
    /// </summary>
    /// <param name="source">The source of the cards to add to the cards of CanvasNet.</param>
    /// <param name="excludedCardIds">The identifiers of the cards to leave out.</param>
    /// <returns>The catalog.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
    /// <exception cref="ArgumentException">Thrown when an identifier is not the identifier of a card.</exception>
    /// <exception cref="HelpCatalogException">Thrown when a card is malformed or does not fit the tree.</exception>
    internal static HelpCatalog Create(HelpSource source, IEnumerable<string> excludedCardIds)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(excludedCardIds);

        return HelpCatalog.Create(builder => CanvasNetHelp.Configure(builder).AddSource(source))
            .Without(excludedCardIds);
    }

    /// <summary>
    ///     Creates the catalog of the application.
    /// </summary>
    /// <returns>The catalog.</returns>
    private static HelpCatalog CreateDefault()
    {
        return Create(CanvasPilotSource, ExcludedCardIds);
    }
}
