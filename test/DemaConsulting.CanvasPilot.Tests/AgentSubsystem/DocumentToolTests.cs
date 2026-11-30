using DemaConsulting.CanvasPilot.AgentSubsystem;
using DemaConsulting.CanvasPilot.ChatSubsystem;
using DemaConsulting.CanvasPilot.PreviewSubsystem;

namespace DemaConsulting.CanvasPilot.Tests;

/// <summary>
///     Unit tests for the document tools of <see cref="ProjectTools" />: <c>document_extract</c> and
///     <c>document_save_image</c>, over a real temporary project and a stand-in for the reader of documents, so that the
///     tests need no real document and run the same every time.
/// </summary>
public sealed class DocumentToolTests : ProjectToolsTestBase
{
    /// <summary>
    ///     The stand-in for the reader of documents.
    /// </summary>
    private readonly FakeDocumentExtractor _extractor = new();

    /// <summary>
    ///     The project tools with the document tools on.
    /// </summary>
    private readonly ProjectTools _tools;

    /// <summary>
    ///     Initializes a new instance of the <see cref="DocumentToolTests" /> class.
    /// </summary>
    public DocumentToolTests()
    {
        _tools = new ProjectTools(Renderer, Style, historyRoot: HistoryRoot, documentExtractor: _extractor);
        _tools.FileWritten += (_, args) => Written.Add(args);
    }

    /// <inheritdoc />
    protected override string? ProjectFile => Path.Combine(Project, "Brochure.canvaspilot");

    /// <summary>
    ///     Gets the folder that stands for the history folder of every project.
    /// </summary>
    private string HistoryRoot => Path.Combine(Root, "history");

    /// <summary>
    ///     Gets the folder where the documents of the project are kept.
    /// </summary>
    private string DocumentFolder => Path.Combine(HistoryRoot, ProjectHistoryKey.Compute(ProjectFile!), ProjectTools.DocumentFolderName);

    /// <summary>
    ///     Test that a document is read once, and that the answer holds the summary, a window of the text with the offset
    ///     for the next call, and the full paths of the pictures.
    /// </summary>
    [Fact]
    public async Task DocumentExtractTool_Extract_Document_AnswersWithTextWindowAndPictures()
    {
        // Arrange: a document whose text is longer than a window
        Put(Path.Combine(Project, "deck.pptx"), "x");
        _extractor.Content = new string('a', DocumentToolPack.MaxContentChars) + "TAIL";

        // Act: read it, then read the next window
        var first = ToolAnswers.Text(await Call(_tools, "document_extract", ("path", "deck.pptx")));
        var second = ToolAnswers.Text(await Call(_tools, "document_extract", ("path", "deck.pptx"), ("offset", DocumentToolPack.MaxContentChars)));

        // Assert: the first has the summary, the hint, and a picture path; the second has the tail; one extraction
        Assert.Contains("SUMMARY-OF-DOCUMENT", first, StringComparison.Ordinal);
        Assert.Contains($"offset {DocumentToolPack.MaxContentChars}", first, StringComparison.Ordinal);
        Assert.Contains(Path.Combine(DocumentFolder, "deck-", string.Empty).TrimEnd('\\'), first, StringComparison.Ordinal);
        Assert.Contains("x.png", first, StringComparison.Ordinal);
        Assert.Contains("TAIL", second, StringComparison.Ordinal);
        Assert.Equal(1, _extractor.Calls);
    }

    /// <summary>
    ///     Test that the extraction is reused while the document is unchanged and made again after it changed.
    /// </summary>
    [Fact]
    public async Task DocumentExtractTool_Extract_ChangedDocument_IsReadAgain()
    {
        // Arrange: a document that was read
        var path = Path.Combine(Project, "report.docx");
        Put(path, "one");
        await Call(_tools, "document_extract", ("path", "report.docx"));
        await Call(_tools, "document_extract", ("path", "report.docx"));
        Assert.Equal(1, _extractor.Calls);

        // Act: change the document and read it again
        Put(path, "a longer text");
        await Call(_tools, "document_extract", ("path", "report.docx"));

        // Assert: it was read a second time
        Assert.Equal(2, _extractor.Calls);
    }

    /// <summary>
    ///     Test that callers reading the same document at once cause one extraction at a time and one in all.
    /// </summary>
    [Fact]
    public async Task DocumentExtractTool_Extract_ConcurrentCalls_ExtractOnceAtATime()
    {
        // Arrange: a document and a slow extractor
        Put(Path.Combine(Project, "deck.pptx"), "x");
        _extractor.Delay = TimeSpan.FromMilliseconds(100);

        // Act: eight simultaneous reads
        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Call(_tools, "document_extract", ("path", "deck.pptx"))));

        // Assert: no two extractions overlapped, one was made, and everybody got the text
        Assert.Equal(1, _extractor.MaxConcurrent);
        Assert.Equal(1, _extractor.Calls);
        Assert.All(answers, a => Assert.Contains("SUMMARY-OF-DOCUMENT", ToolAnswers.Text(a), StringComparison.Ordinal));
    }

    /// <summary>
    ///     Test that a path that leaves the project, a file that is not there, and a file that is not a document are refused
    ///     without reading anything.
    /// </summary>
    [Fact]
    public async Task DocumentExtractTool_Extract_BadPaths_AreRefused()
    {
        // Arrange: a text file
        Put(Path.Combine(Project, "notes.txt"), "x");

        // Act: ask for an escape, a missing file, and the text file
        var escape = ToolAnswers.Text(await Call(_tools, "document_extract", ("path", "../outside.txt")));
        var missing = ToolAnswers.Text(await Call(_tools, "document_extract", ("path", "none.pdf")));
        var wrong = ToolAnswers.Text(await Call(_tools, "document_extract", ("path", "notes.txt")));

        // Assert: nothing was read and the secret was not told
        Assert.Equal(0, _extractor.Calls);
        Assert.DoesNotContain(Secret, escape + missing + wrong, StringComparison.Ordinal);
        Assert.Contains("none.pdf", missing, StringComparison.Ordinal);
        Assert.Contains(".pdf", wrong, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a picture of a document is copied into the project, that the write is reported, and that a source
    ///     outside the folder of the documents or a change of the kind of picture is refused.
    /// </summary>
    [Fact]
    public async Task DocumentSaveImageTool_Save_Picture_CopiesOnlyFromTheDocumentFolder()
    {
        // Arrange: a document that was read
        Put(Path.Combine(Project, "deck.pptx"), "x");
        var answer = ToolAnswers.Text(await Call(_tools, "document_extract", ("path", "deck.pptx")));
        var image = answer.Split('\n').First(line => line.EndsWith("x.png", StringComparison.Ordinal))[2..];

        // Act: copy it, then try a source outside and a different kind of file
        var saved = ToolAnswers.Text(await Call(_tools, "document_save_image", ("image", image), ("path", "logo.png")));
        var outside = ToolAnswers.Text(await Call(_tools, "document_save_image", ("image", Path.Combine(Root, "outside.txt")), ("path", "stolen.png")));
        var kind = ToolAnswers.Text(await Call(_tools, "document_save_image", ("image", image), ("path", "logo.svg")));

        // Assert: the picture is in the project and reported; the other two were not made
        Assert.Contains("created", saved, StringComparison.Ordinal);
        Assert.Equal(FakeDocumentExtractor.Png, GetBytes(Path.Combine(Project, "logo.png")));
        Assert.Equal("logo.png", Assert.Single(Written).RelativePath);
        Assert.False(File.Exists(Path.Combine(Project, "stolen.png")));
        Assert.False(File.Exists(Path.Combine(Project, "logo.svg")));
        Assert.DoesNotContain(Secret, outside + kind, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the picture tool can look at a picture of a document by its full path, and passes the page.
    /// </summary>
    [Fact]
    public async Task RenderImageTool_Render_DocumentPictureAndPage_IsDrawnWithThePage()
    {
        // Arrange: a document that was read, and a renderer that draws what it gets
        Put(Path.Combine(Project, "deck.pptx"), "x");
        var answer = ToolAnswers.Text(await Call(_tools, "document_extract", ("path", "deck.pptx")));
        var image = answer.Split('\n').First(line => line.EndsWith("x.png", StringComparison.Ordinal))[2..];
        Renderer.Answer = file => RenderResult.Success(TestImages.Create(file, 80, 60, []));

        // Act: look at the picture of the document on page 3, and then on page 0
        await Call(_tools, "render_image", ("path", image), ("page", 3));
        var refused = ToolAnswers.Text(await Call(_tools, "render_image", ("path", image), ("page", 0)));

        // Assert: the renderer got page 3 once, and the page 0 was refused
        Assert.Equal(3, Assert.Single(Renderer.Settings)!.Page);
        Assert.Contains("page", refused, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Test that a project with no project file, or tools with no history folder, get no document tools.
    /// </summary>
    [Fact]
    public void ProjectTools_CreatePacks_NoHistoryRootOrProjectFile_OffersNoDocumentTools()
    {
        // Act: the packs without a history root, and for a context without a project file
        var without = new ProjectTools(Renderer, Style).CreatePacks(new AgentToolContext(Project, ProjectFile));
        var unknown = _tools.CreatePacks(new AgentToolContext(Project));
        var known = _tools.CreatePacks(new AgentToolContext(Project, ProjectFile));

        // Assert: only the full context offers the pack
        Assert.DoesNotContain(without, pack => pack.FamilyPrefix == ProjectTools.DocumentPrefix);
        Assert.DoesNotContain(unknown, pack => pack.FamilyPrefix == ProjectTools.DocumentPrefix);
        Assert.Contains(known, pack => pack.FamilyPrefix == ProjectTools.DocumentPrefix);
    }

    /// <summary>
    ///     A reader of documents that writes a small extraction and counts its calls.
    /// </summary>
    private sealed class FakeDocumentExtractor : IDocumentExtractor
    {
        /// <summary>
        ///     The bytes of the picture of the extraction: the signature of a PNG file.
        /// </summary>
        internal static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

        /// <summary>
        ///     Gets or sets the text of the extraction.
        /// </summary>
        internal string Content { get; set; } = "Hello";

        /// <summary>
        ///     Gets the number of extractions made.
        /// </summary>
        internal int Calls { get; private set; }

        /// <summary>
        ///     Gets or sets how long an extraction takes.
        /// </summary>
        internal TimeSpan Delay { get; set; }

        /// <summary>
        ///     Gets the most extractions that ran at the same time.
        /// </summary>
        internal int MaxConcurrent { get; private set; }

        private int _running;

        /// <inheritdoc />
        public IReadOnlyList<string> Extensions { get; } = [".pdf", ".docx", ".xlsx", ".pptx", ".vsdx", ".vsdm"];

        /// <inheritdoc />
        public async Task<DocumentExtraction> ExtractAsync(string documentPath, string folder, CancellationToken cancellationToken = default)
        {
            Calls++;
            var running = Interlocked.Increment(ref _running);
            MaxConcurrent = Math.Max(MaxConcurrent, running);
            if (Delay > TimeSpan.Zero)
            {
                await Task.Delay(Delay, cancellationToken);
            }

            Interlocked.Decrement(ref _running);
            Directory.CreateDirectory(Path.Combine(folder, "images"));
            await File.WriteAllTextAsync(Path.Combine(folder, "summary.txt"), "SUMMARY-OF-DOCUMENT", cancellationToken);
            await File.WriteAllTextAsync(Path.Combine(folder, "content.md"), Content, cancellationToken);
            await File.WriteAllBytesAsync(Path.Combine(folder, "images", "x.png"), Png, cancellationToken);
            return new DocumentExtraction(true, null);
        }
    }
}
