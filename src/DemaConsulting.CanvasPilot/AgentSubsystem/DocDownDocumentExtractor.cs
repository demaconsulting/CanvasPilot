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

using DemaConsulting.DocDown.Core;
using DemaConsulting.DocDown.Office;
using DemaConsulting.DocDown.Pdf;

namespace DemaConsulting.CanvasPilot.AgentSubsystem;

/// <summary>
///     Reads documents with the DocDown libraries: PDF, and Word, Excel, PowerPoint, and Visio files of the Open XML
///     formats.
/// </summary>
/// <remarks>
///     Page pictures are not asked for: the viewer of CanvasNet draws any page of a PDF, PowerPoint, or Visio file on
///     demand, so DocDown extracts only the text, the tables, the comments, and the embedded images. The engine is
///     built once and is safe for concurrent use. The folder is overwritten, so an earlier extraction of the same
///     document is replaced.
/// </remarks>
internal sealed class DocDownDocumentExtractor : IDocumentExtractor
{
    /// <summary>
    ///     Reads the documents.
    /// </summary>
    private readonly DocDownEngine _engine = new DocDownBuilder().AddPdf().AddOffice().Build();

    /// <inheritdoc />
    public IReadOnlyList<string> Extensions { get; } = [".pdf", ".docx", ".xlsx", ".pptx", ".vsdx", ".vsdm"];

    /// <inheritdoc />
    public async Task<DocumentExtraction> ExtractAsync(string documentPath, string folder, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);

        var options = new ExtractionOptions { ScratchFolder = ScratchFolderMode.Overwrite };
        var result = await _engine.ExtractAsync(documentPath, folder, options, cancellationToken).ConfigureAwait(false);
        return result.Outcome == ExtractionOutcome.Unreadable
            ? new DocumentExtraction(false, result.Failure?.Explanation ?? "The document could not be read.")
            : new DocumentExtraction(true);
    }
}
