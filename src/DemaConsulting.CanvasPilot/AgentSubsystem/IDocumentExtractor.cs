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

namespace DemaConsulting.CanvasPilot.AgentSubsystem;

/// <summary>
///     Reads a PDF or Office document and writes what it holds into a folder: the layout of DocDown, which is
///     <c>summary.txt</c>, <c>content.md</c> (the text and tables as Markdown), <c>review-comments.md</c> (only when the
///     document has comments), and the folder <c>images</c> with the embedded pictures.
/// </summary>
/// <remarks>
///     The seam exists so that the tools of the copilot can be tested without real documents; the application uses
///     <see cref="DocDownDocumentExtractor" />. An implementation reads the document and writes only below the folder it
///     is given, and is safe for concurrent use.
/// </remarks>
public interface IDocumentExtractor
{
    /// <summary>
    ///     Gets the extensions, with the leading dot, of the documents that can be read.
    /// </summary>
    IReadOnlyList<string> Extensions { get; }

    /// <summary>
    ///     Extracts a document into a folder, replacing what the folder held.
    /// </summary>
    /// <param name="documentPath">The full path of the document.</param>
    /// <param name="folder">The full path of the folder to write into; it is created when it does not exist.</param>
    /// <param name="cancellationToken">Cancels the extraction.</param>
    /// <returns>Whether the folder holds the layout, and the reason when it does not.</returns>
    Task<DocumentExtraction> ExtractAsync(string documentPath, string folder, CancellationToken cancellationToken = default);
}

/// <summary>
///     The outcome of reading a document.
/// </summary>
/// <param name="Succeeded"><see langword="true" /> when the folder holds the layout.</param>
/// <param name="Failure">Why the document could not be read; <see langword="null" /> when it was.</param>
public sealed record DocumentExtraction(bool Succeeded, string? Failure = null);
