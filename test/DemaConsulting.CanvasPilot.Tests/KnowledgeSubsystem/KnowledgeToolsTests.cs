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
///     Unit tests for <see cref="KnowledgeTools" />: the description of the tool that gives the drawing knowledge to an
///     assistant, and that it answers every call and never throws.
/// </summary>
public sealed class KnowledgeToolsTests
{
    /// <summary>
    ///     Validates that the description names the tool, says what it is for, and has the schema of its arguments.
    /// </summary>
    [Fact]
    public void KnowledgeTools_CreateHelpTool_Descriptor_NamesTheToolAndItsArguments()
    {
        // Arrange / Act
        var tool = KnowledgeTools.CreateHelpTool(KnowledgeCatalog.Default);

        // Assert: the name, a description that names the sources, and a schema that is an object with the arguments
        Assert.Equal(KnowledgeTools.HelpToolName, tool.Name);
        Assert.False(string.IsNullOrWhiteSpace(tool.Description));
        using var schema = JsonDocument.Parse(tool.ParametersSchema);
        var properties = schema.RootElement.GetProperty("properties");
        Assert.All(new[] { "topic", "example", "query" }, name => Assert.True(properties.TryGetProperty(name, out _)));
        Assert.False(schema.RootElement.GetProperty("additionalProperties").GetBoolean());
        Assert.Same(tool.GetType(), KnowledgeTools.CreateAll(KnowledgeCatalog.Default)[0].GetType());
        Assert.Single(KnowledgeTools.CreateAll(KnowledgeCatalog.Default));
    }

    /// <summary>
    ///     Validates that a missing catalog is refused.
    /// </summary>
    [Fact]
    public void KnowledgeTools_CreateHelpTool_NullCatalog_ThrowsArgumentNullException()
    {
        // Arrange / Act / Assert
        Assert.Throws<ArgumentNullException>(() => KnowledgeTools.CreateHelpTool(null!));
        Assert.Throws<ArgumentNullException>(() => KnowledgeTools.CreateAll(null!));
    }

    /// <summary>
    ///     Validates that a call without arguments answers the index and that a card, an example, and a search are
    ///     answered from the catalog.
    /// </summary>
    /// <param name="arguments">The arguments of the call.</param>
    /// <param name="expected">The text that the answer holds.</param>
    [Theory]
    [InlineData(null, "canvaspilot")]
    [InlineData("", "canvaspilot")]
    [InlineData("{}", "svg")]
    [InlineData("""{"topic":"svg/framed-figure"}""", "svg/framed-figure")]
    [InlineData("""{"example":"mark-payload"}""", "\"note\"")]
    [InlineData("""{"query":"gantt"}""", "mermaid/gantt")]
    public void KnowledgeTools_Invoke_IndexCardExampleAndQuery_AreAnsweredFromTheCatalog(string? arguments, string expected)
    {
        // Arrange
        var tool = KnowledgeTools.CreateHelpTool(KnowledgeCatalog.Default);

        // Act
        var answer = tool.Invoke(arguments!);

        // Assert
        Assert.Contains(expected, answer, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that arguments that cannot be used are answered with a message and never throw, and that a card that
    ///     is left out of the catalog is not found.
    /// </summary>
    /// <param name="arguments">The arguments of the call.</param>
    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"topic":5}""")]
    [InlineData("""{"unknown":"x"}""")]
    [InlineData("""{"topic":"svg/options"}""")]
    [InlineData("""{"topic":"no/such/card"}""")]
    public void KnowledgeTools_Invoke_BadArgumentsOrHiddenCard_AreAnsweredAndNeverThrow(string arguments)
    {
        // Arrange
        var tool = KnowledgeTools.CreateHelpTool(KnowledgeCatalog.Default);

        // Act
        var answer = tool.Invoke(arguments);

        // Assert: a text that does not hold the text of a hidden card
        Assert.False(string.IsNullOrWhiteSpace(answer));
        Assert.DoesNotContain("# SVG options", answer, StringComparison.Ordinal);
    }
}
