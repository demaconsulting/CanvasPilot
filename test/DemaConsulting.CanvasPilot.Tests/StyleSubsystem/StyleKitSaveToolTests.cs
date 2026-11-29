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

using DemaConsulting.CanvasPilot.StyleSubsystem;

namespace DemaConsulting.CanvasPilot.Tests;

/// <summary>
///     Unit tests for <see cref="StyleKitSaveTool" />: a kit is created and updated only after the user confirms, read-only
///     kits are never changed, invalid kits are refused, and the user is asked whether the project should use the kit.
/// </summary>
public sealed class StyleKitSaveToolTests : IDisposable
{
    /// <summary>
    ///     A valid call that creates a kit.
    /// </summary>
    private const string CreateJson =
        """{"name":"Acme Brand","palette":{"background":"#ffffff","text":"#111111","primary":"#e63946"},"fonts":{"heading":"Georgia"}}""";

    /// <summary>
    ///     The places that hold the kits.
    /// </summary>
    private readonly StyleKitPlaces _places = new();

    /// <summary>
    ///     The style of the project.
    /// </summary>
    private readonly FakeActiveStyle _active = new();

    /// <summary>
    ///     The questions that the user was asked.
    /// </summary>
    private readonly List<string> _questions = [];

    /// <summary>
    ///     The answers of the user, in order; a question with no answer left is answered with no.
    /// </summary>
    private readonly Queue<bool> _answers = new();

    /// <summary>
    ///     Initializes a new instance of the <see cref="StyleKitSaveToolTests" /> class with an open project.
    /// </summary>
    public StyleKitSaveToolTests()
    {
        _places.OpenProject();
    }

    /// <inheritdoc />
    public void Dispose() => _places.Dispose();

    /// <summary>
    ///     A confirmed new kit is written to the project with a normalized palette and an id from the name, and a second
    ///     confirmation makes it the style of the project.
    /// </summary>
    [Fact]
    public async Task StyleKitSaveTool_Invoke_NewKitConfirmed_SavesItAndUsesIt()
    {
        // Arrange
        _answers.Enqueue(true);
        _answers.Enqueue(true);
        var tool = await CreateAsync();

        // Act
        var answer = tool.Invoke(CreateJson);

        // Assert
        var entry = _places.Catalog!.Resolve("acme-brand");
        Assert.NotNull(entry);
        Assert.Equal(StyleKitLocation.Project, entry.Location);
        Assert.Equal("#E63946", entry.Kit.Palette["primary"]);
        Assert.Equal("Georgia", entry.Kit.Fonts.Heading);
        Assert.Equal("acme-brand", _active.ActiveId);
        Assert.Contains("now uses it", answer, StringComparison.Ordinal);
        Assert.Contains("#E63946", _questions[0], StringComparison.Ordinal);
    }

    /// <summary>
    ///     When the user does not confirm, nothing is written.
    /// </summary>
    [Fact]
    public async Task StyleKitSaveTool_Invoke_NotConfirmed_SavesNothing()
    {
        // Arrange
        _answers.Enqueue(false);
        var tool = await CreateAsync();

        // Act
        var answer = tool.Invoke(CreateJson);

        // Assert
        Assert.Null(_places.Catalog!.Resolve("acme-brand"));
        Assert.Contains("nothing was saved", answer, StringComparison.Ordinal);
    }

    /// <summary>
    ///     An update changes only what is given, merges the palette, and keeps the place of the kit.
    /// </summary>
    [Fact]
    public async Task StyleKitSaveTool_Invoke_UpdateOfUserKit_MergesPaletteAndKeepsLocation()
    {
        // Arrange
        StyleKitPlaces.WriteKit(_places.User, StyleKitPlaces.Kit("mine", "old"));
        _answers.Enqueue(true);
        _answers.Enqueue(false);
        var tool = await CreateAsync();

        // Act
        var answer = tool.Invoke("""{"id":"mine","palette":{"primary":"#00FF00"},"notes":"Be bold."}""");

        // Assert
        var entry = _places.Catalog!.Resolve("mine");
        Assert.NotNull(entry);
        Assert.Equal(StyleKitLocation.User, entry.Location);
        Assert.Equal("#00FF00", entry.Kit.Palette["primary"]);
        Assert.Equal("#FFFFFF", entry.Kit.Palette["background"]);
        Assert.Equal("old", entry.Kit.Description);
        Assert.Equal("Be bold.", entry.Kit.Guidance.Notes);
        Assert.Contains("chose not to use", answer, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A read-only kit is never changed; the answer says how to save a copy, and a copy keeps the original.
    /// </summary>
    [Fact]
    public async Task StyleKitSaveTool_Invoke_ReadOnlyKit_RefusesThenSavesACopy()
    {
        // Arrange
        StyleKitPlaces.WriteKit(_places.BuiltIn, StyleKitPlaces.Kit("clean", "original"));
        _answers.Enqueue(true);
        _answers.Enqueue(false);
        var tool = await CreateAsync();

        // Act
        var refused = tool.Invoke("""{"id":"clean","palette":{"primary":"#00FF00"}}""");
        var copied = tool.Invoke("""{"basedOn":"clean","name":"Clean Plus","palette":{"primary":"#00FF00"}}""");

        // Assert
        Assert.Contains("basedOn", refused, StringComparison.Ordinal);
        Assert.Equal("#2563EB", _places.Catalog!.Resolve("clean")!.Kit.Palette["primary"]);
        var copy = _places.Catalog.Entries.Single(e => e.Kit.Name == "Clean Plus");
        Assert.Equal("#00FF00", copy.Kit.Palette["primary"]);
        Assert.Equal("original", copy.Kit.Description);
        Assert.Contains("Saved", copied, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A kit that is not valid, or a call that lacks what a new kit needs, is answered with a message and asks nothing.
    /// </summary>
    [Fact]
    public async Task StyleKitSaveTool_Invoke_BadArguments_AnswersAnErrorWithoutAsking()
    {
        // Arrange
        var tool = await CreateAsync();

        // Act
        var answers = new[]
        {
            tool.Invoke("{}"),
            tool.Invoke("""{"name":"X"}"""),
            tool.Invoke("""{"name":"X","palette":{"background":"red"}}"""),
            tool.Invoke("""{"name":"X","palette":{"background":"#FFFFFF"}}"""),
            tool.Invoke("""{"id":"nope"}"""),
            tool.Invoke("not json"),
        };

        // Assert
        Assert.All(answers, a => Assert.StartsWith("Error: ", a, StringComparison.Ordinal));
        Assert.Empty(_questions);
    }

    /// <summary>
    ///     Creates the catalog, finds the kits, and creates the tool.
    /// </summary>
    /// <returns>The tool.</returns>
    private async Task<DemaConsulting.CanvasPilot.KnowledgeSubsystem.KnowledgeTool> CreateAsync()
    {
        _places.Catalog = _places.CreateCatalog();
        await _places.Catalog.RefreshAsync(TestContext.Current.CancellationToken);
        return StyleKitSaveTool.Create(
            _places.Catalog,
            _active,
            (title, message, button) =>
            {
                _questions.Add(message);
                return Task.FromResult(_answers.Count > 0 && _answers.Dequeue());
            });
    }
}
