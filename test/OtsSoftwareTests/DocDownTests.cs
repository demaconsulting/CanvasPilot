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

using System.IO.Compression;
using DemaConsulting.DocDown.Core;
using DemaConsulting.DocDown.Office;
using DemaConsulting.DocDown.Pdf;

namespace OtsSoftwareTests;

/// <summary>
///     Self-validation tests for the DemaConsulting.DocDown off-the-shelf software item: the library that reads PDF and
///     Microsoft Office documents into text, tables, and pictures for the AI copilot. They use a small Word document that
///     the test builds, so that no binary file is kept in the repository.
/// </summary>
public sealed class DocDownTests : IDisposable
{
    /// <summary>
    ///     The folder of the test, which holds the documents and the extractions.
    /// </summary>
    private readonly string _folder = Directory.CreateTempSubdirectory("canvaspilot-docdown-").FullName;

    /// <inheritdoc />
    public void Dispose()
    {
        Directory.Delete(_folder, true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    ///     Test that a Word document is extracted into a folder with a summary and the text as Markdown, and that
    ///     extracting it again over the same folder replaces the earlier extraction.
    /// </summary>
    [Fact]
    public async Task DocDown_Extract_WordDocument_ProducesSummaryAndText()
    {
        // Arrange: the engine the application builds, and a document with one paragraph
        var engine = new DocDownBuilder().AddPdf().AddOffice().Build();
        var document = Path.Combine(_folder, "memo.docx");
        WriteWordDocument(document, "Quarterly results are up.");
        var output = Path.Combine(_folder, "memo-out");
        var options = new ExtractionOptions { ScratchFolder = ScratchFolderMode.Overwrite };

        // Act: extract twice over the same folder
        var first = await engine.ExtractAsync(document, output, options, TestContext.Current.CancellationToken);
        var second = await engine.ExtractAsync(document, output, options, TestContext.Current.CancellationToken);

        // Assert: both produced a summary and the text, and the text is in the content file
        Assert.Equal(ExtractionOutcome.Produced, first.Outcome);
        Assert.Equal(ExtractionOutcome.Produced, second.Outcome);
        Assert.True(File.Exists(Path.Combine(output, "summary.txt")));
        Assert.Contains("Quarterly results are up", await File.ReadAllTextAsync(Path.Combine(output, "content.md"), TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a file that claims to be a document but is not one is reported as unreadable with an explanation,
    ///     and does not throw.
    /// </summary>
    [Fact]
    public async Task DocDown_Extract_BrokenDocument_IsReportedUnreadableWithoutThrowing()
    {
        // Arrange: a text file with the name of a Word document
        var engine = new DocDownBuilder().AddPdf().AddOffice().Build();
        var document = Path.Combine(_folder, "broken.docx");
        await File.WriteAllTextAsync(document, "this is not a document", TestContext.Current.CancellationToken);

        // Act
        var result = await engine.ExtractAsync(
            document,
            Path.Combine(_folder, "broken-out"),
            new ExtractionOptions { ScratchFolder = ScratchFolderMode.Overwrite },
            TestContext.Current.CancellationToken);

        // Assert: the outcome tells it, and there is an explanation to give to the model
        Assert.Equal(ExtractionOutcome.Unreadable, result.Outcome);
        Assert.False(string.IsNullOrWhiteSpace(result.Failure?.Explanation));
    }

    /// <summary>
    ///     Writes the smallest Word document that has one paragraph of text.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <param name="text">The text of the paragraph.</param>
    private static void WriteWordDocument(string path, string text)
    {
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        Add(archive, "[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>");
        Add(archive, "_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>");
        Add(archive, "word/document.xml", $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body><w:p><w:r><w:t>{text}</w:t></w:r></w:p></w:body></w:document>");
    }

    /// <summary>
    ///     Adds a text entry to an archive.
    /// </summary>
    /// <param name="archive">The archive.</param>
    /// <param name="name">The name of the entry.</param>
    /// <param name="content">The text of the entry.</param>
    private static void Add(ZipArchive archive, string name, string content)
    {
        var entry = archive.CreateEntry(name);
        using var writer = new StreamWriter(entry.Open());
        writer.Write(content);
    }
}
