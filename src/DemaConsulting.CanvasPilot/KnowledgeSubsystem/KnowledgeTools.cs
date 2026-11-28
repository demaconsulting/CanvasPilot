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

namespace DemaConsulting.CanvasPilot.KnowledgeSubsystem;

/// <summary>
///     Describes the tools that give an assistant the drawing knowledge: today one tool, <c>canvasnet_help</c>, that
///     answers with the index of the cards, a card, an example, or the result of a search.
/// </summary>
/// <remarks>
///     <para>
///         The tool is the <see cref="HelpAgentTool" /> of DemaConsulting.HelpCards over the catalog, handed on as a plain
///         description (<see cref="KnowledgeTool" />) so it can be given to the tool mechanism of any provider of a
///         language model without the unit depending on one. The function never throws: an argument that cannot be used
///         is answered with a message that says what to send instead, because an assistant corrects itself from a
///         message and cannot from an exception. The answers are the same for the same arguments and the same cards, and
///         the function holds no state, so it is safe for concurrent use.
///     </para>
/// </remarks>
public static class KnowledgeTools
{
    /// <summary>
    ///     The name of the tool that gives the drawing knowledge.
    /// </summary>
    public const string HelpToolName = "canvasnet_help";

    /// <summary>
    ///     Creates the tool that gives the drawing knowledge.
    /// </summary>
    /// <param name="catalog">The catalog that holds the cards.</param>
    /// <returns>The tool.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="catalog" /> is <see langword="null" />.</exception>
    public static KnowledgeTool CreateHelpTool(HelpCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var tool = HelpAgentTools.Create(catalog, new HelpAgentToolOptions { Name = HelpToolName });
        return new KnowledgeTool(tool.Name, tool.Description, tool.ParametersSchema, argumentsJson => tool.Invoke(argumentsJson));
    }

    /// <summary>
    ///     Creates every tool that gives the drawing knowledge.
    /// </summary>
    /// <param name="catalog">The catalog that holds the cards.</param>
    /// <returns>The tools; today only <c>canvasnet_help</c>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="catalog" /> is <see langword="null" />.</exception>
    public static IReadOnlyList<KnowledgeTool> CreateAll(HelpCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return [CreateHelpTool(catalog)];
    }
}
