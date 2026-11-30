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

using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DemaConsulting.AgentKit.Core;
using DemaConsulting.CanvasPilot.StyleSubsystem;
using Microsoft.Extensions.AI;

namespace DemaConsulting.CanvasPilot.AgentSubsystem;

/// <summary>
///     The tool pack with the tools that let the model use what is inside a document of the project:
///     <c>document_extract</c> reads a PDF, Word, Excel, PowerPoint, or Visio file and returns its text, tables, and
///     comments, and names the pictures that were inside it; <c>document_save_image</c> copies one of those pictures into
///     the project.
/// </summary>
/// <remarks>
///     <para>
///         <b>Where the output goes.</b> The extracted files are written into the document folder of the project, which
///         lies next to the chat history of the project, outside the project folder, and so has the life of the chat
///         session: it is kept when the project is reopened and is deleted with the history. The source document is only
///         read. Each document has a folder of its own, named from its path, and an extraction is reused while the
///         document is unchanged (same size and time of change), so the model can read a long document in several calls
///         without reading it again.
///     </para>
///     <para>
///         <b>What may be read.</b> A document of the project by a path that passes the checks of
///         <see cref="ProjectPathGuard" />. <c>document_save_image</c> reads only a file inside the document folder and
///         writes only where <c>project_write</c> may write, never into the style kits of the user.
///     </para>
///     <para>
///         <b>What comes back.</b> The summary of the extraction, then a window of at most
///         <see cref="MaxContentChars" /> characters of the text, with the offset to ask for the next window, then the
///         comments (in the first window), and the full paths of the pictures, which <c>render_image</c> draws. A document
///         that cannot be read is an ordinary answer with the reason, and the tools do not throw. The pack is safe for
///         concurrent use.
///     </para>
/// </remarks>
internal sealed class DocumentToolPack : IToolPack
{
    /// <summary>
    ///     The name of the tool that reads a document.
    /// </summary>
    internal const string ExtractToolName = "document_extract";

    /// <summary>
    ///     The name of the tool that copies an extracted picture into the project.
    /// </summary>
    internal const string SaveImageToolName = "document_save_image";

    /// <summary>
    ///     The most characters of the text that one answer holds.
    /// </summary>
    internal const int MaxContentChars = 20_000;

    /// <summary>
    ///     The most pictures that one answer names; the rest is counted.
    /// </summary>
    internal const int MaxListedImages = 100;

    /// <summary>
    ///     The largest document that is read: 100 MiB.
    /// </summary>
    internal const long MaxDocumentBytes = 100L * 1024 * 1024;

    /// <summary>
    ///     The largest picture that is copied into the project: 16 MiB.
    /// </summary>
    internal const long MaxImageBytes = 16L * 1024 * 1024;

    /// <summary>
    ///     The most characters of the summary and of the comments that one answer holds.
    /// </summary>
    private const int MaxSideChars = 4_000;

    /// <summary>
    ///     The locks that let one caller at a time extract and read the folder of a document, by folder.
    /// </summary>
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new(StringComparer.Ordinal);

    /// <summary>
    ///     Reads the documents.
    /// </summary>
    private readonly IDocumentExtractor _extractor;

    /// <summary>
    ///     Tells which files are pictures.
    /// </summary>
    private readonly ProjectFileKinds _kinds;

    /// <summary>
    ///     Receives the call lines of the log.
    /// </summary>
    private readonly ToolCallLog _log;

    /// <summary>
    ///     The full path of the folder that holds the extractions of this project.
    /// </summary>
    private readonly string _documentFolder;

    /// <summary>
    ///     Called after a picture was copied into the project.
    /// </summary>
    private readonly Action<FileWrittenEventArgs> _fileWritten;

    /// <summary>
    ///     Initializes a new instance of the <see cref="DocumentToolPack" /> class.
    /// </summary>
    /// <param name="extractor">Reads the documents.</param>
    /// <param name="kinds">Tells which files are pictures.</param>
    /// <param name="log">Receives the metadata of every call.</param>
    /// <param name="documentFolder">The folder that holds the extractions of the project.</param>
    /// <param name="fileWritten">Called after a picture was copied into the project.</param>
    internal DocumentToolPack(IDocumentExtractor extractor, ProjectFileKinds kinds, ToolCallLog log, string documentFolder, Action<FileWrittenEventArgs> fileWritten)
    {
        _extractor = extractor;
        _kinds = kinds;
        _log = log;
        _documentFolder = Path.GetFullPath(documentFolder);
        _fileWritten = fileWritten;
    }

    /// <inheritdoc />
    public string FamilyPrefix => ProjectTools.DocumentPrefix;

    /// <inheritdoc />
    public HostCapabilities RequiredCapabilities => HostCapabilities.None;

    /// <inheritdoc />
    public IEnumerable<AIFunction> CreateTools(PathPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);

        return
        [
            GuardedToolFactory.Create(
                async ([Description("The path of the document, relative to the project folder, such as 'brief.docx'.")] string path,
                    [Description("Optional number of characters to skip, to read the next part of a long document. Default 0. The answer tells which offset comes next.")] int offset = 0,
                    CancellationToken cancellationToken = default)
                    => await ExtractAsync(policy, path, offset, cancellationToken).ConfigureAwait(false),
                ExtractToolName,
                "Reads a document of the project (" + string.Join(", ", _extractor.Extensions)
                + ") and returns its text and tables as Markdown, its comments, and the full paths of the pictures inside it. At most "
                + MaxContentChars.ToString("N0", CultureInfo.InvariantCulture)
                + " characters come back at a time; use offset for the rest. Draw a picture with render_image, or a page of a PDF, PowerPoint, or Visio file with render_image and its page. The document is not changed.")
                .AsGuarded(policy.Limits),
            GuardedToolFactory.Create(
                ([Description("The full path of a picture that document_extract named.")] string image,
                    [Description("Where to put the copy, relative to the project folder, such as 'images/logo.png'. Folders are created as needed.")] string path)
                    => SaveImage(policy, image, path),
                SaveImageToolName,
                "Copies a picture that document_extract found inside a document into the project, so a drawing can use it. An existing file of that name is replaced. Pictures of at most "
                + (MaxImageBytes / (1024 * 1024)).ToString(CultureInfo.InvariantCulture) + " MiB are copied.").AsGuarded(policy.Limits),
        ];
    }

    /// <summary>
    ///     Reads a document, or finds the earlier extraction of it, and builds the answer.
    /// </summary>
    /// <param name="policy">The path policy of the project.</param>
    /// <param name="request">The path as the model sent it.</param>
    /// <param name="offset">The number of characters of the text to skip.</param>
    /// <param name="cancellationToken">Cancels the extraction when the turn is stopped.</param>
    /// <returns>The answer for the model.</returns>
    private async Task<object> ExtractAsync(PathPolicy policy, string? request, int offset, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (offset < 0)
            {
                _log.Record(ExtractToolName, null, null, ToolCallLog.Refused);
                return ToolResult.Text("The offset must be 0 or more.");
            }

            if (!ProjectPathGuard.TryResolve(policy, request, false, out var full, out var relative, out var refusal))
            {
                _log.Record(ExtractToolName, null, null, ToolCallLog.Refused);
                return ToolResult.Denied(DenialReason.PathNotPermitted, refusal);
            }

            if (!File.Exists(full))
            {
                _log.Record(ExtractToolName, relative, null, ToolCallLog.Refused);
                return ToolResult.Denied(DenialReason.TargetNotFound, $"There is no file '{relative}' in the project. Use project_list to see the files.");
            }

            if (!_extractor.Extensions.Contains(Path.GetExtension(full), StringComparer.OrdinalIgnoreCase))
            {
                _log.Record(ExtractToolName, relative, null, ToolCallLog.Refused);
                return ToolResult.Denied(DenialReason.UnsupportedMediaType, $"'{relative}' is not a document that can be read. Allowed: {string.Join(", ", _extractor.Extensions)}.");
            }

            var info = new FileInfo(full);
            if (info.Length > MaxDocumentBytes)
            {
                _log.Record(ExtractToolName, relative, info.Length, ToolCallLog.Refused);
                return ToolResult.Denied(DenialReason.ResourceTooLarge, $"'{relative}' is larger than {MaxDocumentBytes / (1024 * 1024)} MiB and cannot be read.");
            }

            var folder = FolderOf(relative);

            // One caller at a time per extraction, so that nobody reads a folder that another is replacing
            var gate = Gates.GetOrAdd(folder, _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            string answer;
            try
            {
                var (failure, characters) = await EnsureExtractedAsync(full, folder, info, cancellationToken).ConfigureAwait(false);
                if (failure is not null)
                {
                    _log.Record(ExtractToolName, relative, null, ToolCallLog.Failed);
                    return ToolResult.Text($"'{relative}' could not be read. {failure}");
                }

                answer = await DescribeAsync(relative, folder, offset, characters, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                gate.Release();
            }

            _log.Record(ExtractToolName, relative, answer.Length, ToolCallLog.Done);
            return ToolResult.Text(answer);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The turn was stopped: that is not a failure of the tool
            throw;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Record(ExtractToolName, null, null, ToolCallLog.Failed);
            return ToolResult.Text($"The document could not be read ({ex.GetType().Name}).");
        }
    }

    /// <summary>
    ///     Makes sure the folder of a document holds an extraction of the document as it is now.
    /// </summary>
    /// <param name="full">The full path of the document.</param>
    /// <param name="folder">The folder of the document.</param>
    /// <param name="info">The size and time of change of the document.</param>
    /// <param name="cancellationToken">Cancels the extraction.</param>
    /// <returns>The reason the document could not be read, or <see langword="null" /> when the folder is ready, and the number of characters of the text.</returns>
    private async Task<(string? Failure, long Characters)> EnsureExtractedAsync(string full, string folder, FileInfo info, CancellationToken cancellationToken)
    {
        // The stamp lies beside the folder, because the extraction replaces everything inside it
        var stamp = folder + ".stamp";
        var current = string.Create(CultureInfo.InvariantCulture, $"{info.Length}|{info.LastWriteTimeUtc.Ticks}");
        if (File.Exists(stamp) && File.Exists(Path.Combine(folder, "summary.txt")))
        {
            var parts = (await File.ReadAllTextAsync(stamp, cancellationToken).ConfigureAwait(false)).Split('|');
            if (parts.Length == 3 && $"{parts[0]}|{parts[1]}" == current && long.TryParse(parts[2], CultureInfo.InvariantCulture, out var known))
            {
                return (null, known);
            }
        }

        Directory.CreateDirectory(_documentFolder);
        File.Delete(stamp);
        var result = await _extractor.ExtractAsync(full, folder, cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            return (result.Failure ?? "The document could not be read.", 0);
        }

        // The length is counted once, so that paging through the text never has to read all of it
        var characters = await CountCharactersAsync(Path.Combine(folder, "content.md"), cancellationToken).ConfigureAwait(false);
        await File.WriteAllTextAsync(stamp, string.Create(CultureInfo.InvariantCulture, $"{current}|{characters}"), cancellationToken).ConfigureAwait(false);
        return (null, characters);
    }

    /// <summary>
    ///     Builds the answer from the files of an extraction.
    /// </summary>
    /// <param name="relative">The path of the document, for the text.</param>
    /// <param name="folder">The folder of the extraction.</param>
    /// <param name="offset">The number of characters of the text to skip.</param>
    /// <param name="characters">The number of characters of the text.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The answer.</returns>
    private static async Task<string> DescribeAsync(string relative, string folder, int offset, long characters, CancellationToken cancellationToken)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"Read '{relative}'.");

        var summary = await ReadAsync(Path.Combine(folder, "summary.txt"), cancellationToken).ConfigureAwait(false);
        if (summary is not null)
        {
            text.Append("\n\nSummary:\n").Append(Truncate(summary, MaxSideChars));
        }

        var window = characters == 0 ? string.Empty : await ReadWindowAsync(Path.Combine(folder, "content.md"), offset, (int)Math.Min(MaxContentChars, characters), cancellationToken).ConfigureAwait(false);
        if (characters == 0 || (offset == 0 && characters <= MaxContentChars && string.IsNullOrWhiteSpace(window)))
        {
            text.Append("\n\nThe document has no text.");
        }
        else if (offset >= characters)
        {
            text.Append(CultureInfo.InvariantCulture, $"\n\nThe text has {characters:N0} characters, so there is nothing at offset {offset:N0}.");
        }
        else
        {
            var length = window.Length;
            text.Append(CultureInfo.InvariantCulture, $"\n\nText, characters {offset:N0} to {offset + length:N0} of {characters:N0}:\n");
            text.Append(window);
            if (offset + length < characters)
            {
                text.Append(CultureInfo.InvariantCulture, $"\n\n(More text follows: call again with offset {offset + length}.)");
            }
        }

        if (offset == 0)
        {
            var comments = await ReadAsync(Path.Combine(folder, "review-comments.md"), cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(comments))
            {
                text.Append("\n\nComments of reviewers:\n").Append(Truncate(comments, MaxSideChars));
            }
        }

        var images = Directory.Exists(Path.Combine(folder, "images"))
            ? Directory.EnumerateFiles(Path.Combine(folder, "images"), "*", SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase).ToList()
            : [];
        if (images.Count > 0)
        {
            text.Append(CultureInfo.InvariantCulture, $"\n\nPictures inside the document ({images.Count}); draw one with render_image or copy it into the project with document_save_image:");
            foreach (var image in images.Take(MaxListedImages))
            {
                text.Append("\n- ").Append(image);
            }

            if (images.Count > MaxListedImages)
            {
                text.Append(CultureInfo.InvariantCulture, $"\n- and {images.Count - MaxListedImages} more.");
            }
        }

        return text.ToString();
    }

    /// <summary>
    ///     Copies a picture of an extraction into the project.
    /// </summary>
    /// <param name="policy">The path policy of the project.</param>
    /// <param name="image">The full path of the picture, as document_extract named it.</param>
    /// <param name="path">Where to put the copy, relative to the project folder.</param>
    /// <returns>The answer for the model.</returns>
    private object SaveImage(PathPolicy policy, string? image, string? path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(image) || !Path.IsPathFullyQualified(image))
            {
                _log.Record(SaveImageToolName, null, null, ToolCallLog.Refused);
                return ToolResult.Denied(DenialReason.InvalidRequest, "The image must be the full path of a picture that document_extract named.");
            }

            if (!ProjectPathGuard.TryResolveUnder(_documentFolder, image, out var source, out _, out var sourceRefusal))
            {
                _log.Record(SaveImageToolName, null, null, ToolCallLog.Refused);
                return ToolResult.Denied(DenialReason.PathNotPermitted, sourceRefusal);
            }

            if (!File.Exists(source))
            {
                _log.Record(SaveImageToolName, null, null, ToolCallLog.Refused);
                return ToolResult.Denied(DenialReason.TargetNotFound, "There is no such picture. Call document_extract to list the pictures of the document.");
            }

            if (!ProjectPathGuard.TryResolve(policy, path, true, out var target, out var relative, out var refusal))
            {
                _log.Record(SaveImageToolName, null, null, ToolCallLog.Refused);
                return ToolResult.Denied(DenialReason.PathNotPermitted, refusal);
            }

            var segments = relative.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length > 0 && string.Equals(segments[0], StyleKitCatalog.ProjectFolderName, StringComparison.OrdinalIgnoreCase))
            {
                _log.Record(SaveImageToolName, relative, null, ToolCallLog.Refused);
                return ToolResult.Denied(
                    DenialReason.PathNotPermitted,
                    $"'{relative}' is in the '{StyleKitCatalog.ProjectFolderName}' folder, which holds the style kits of the user. Style kit files cannot be written.");
            }

            if (!_kinds.IsBinaryImage(target) || !string.Equals(Path.GetExtension(target), Path.GetExtension(source), StringComparison.OrdinalIgnoreCase))
            {
                _log.Record(SaveImageToolName, relative, null, ToolCallLog.Refused);
                return ToolResult.Denied(
                    DenialReason.UnsupportedMediaType,
                    $"'{relative}' cannot be written. Give a name with the extension of the picture ({Path.GetExtension(source)}), which must be a picture format that CanvasNet draws.");
            }

            var size = new FileInfo(source).Length;
            if (size > MaxImageBytes)
            {
                _log.Record(SaveImageToolName, relative, size, ToolCallLog.Refused);
                return ToolResult.Denied(DenialReason.ResourceTooLarge, $"The picture is larger than {MaxImageBytes / (1024 * 1024)} MiB and cannot be copied.");
            }

            if (Directory.Exists(target))
            {
                _log.Record(SaveImageToolName, relative, null, ToolCallLog.Refused);
                return ToolResult.Denied(DenialReason.InvalidRequest, $"'{relative}' is a folder, not a file.");
            }

            var existed = File.Exists(target);
            CopyOver(source, target);
            _log.Record(SaveImageToolName, relative, size, ToolCallLog.Done);
            RaiseFileWritten(new FileWrittenEventArgs(relative, !existed));
            return ToolResult.Text(existed
                ? $"File '{relative}' replaced ({size.ToString("N0", CultureInfo.InvariantCulture)} bytes)."
                : $"File '{relative}' created ({size.ToString("N0", CultureInfo.InvariantCulture)} bytes).");
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            _log.Record(SaveImageToolName, null, null, ToolCallLog.Failed);
            return ToolResult.Text($"The picture could not be copied ({ex.GetType().Name}).");
        }
    }

    /// <summary>
    ///     Copies a file over another by way of a temporary file in the same folder, so that a failure leaves the old file
    ///     as it was and a hard link is never written through.
    /// </summary>
    /// <param name="source">The file to copy.</param>
    /// <param name="target">The file to create or replace.</param>
    private static void CopyOver(string source, string target)
    {
        var folder = Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(folder);
        var temp = Path.Combine(folder, "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.Copy(source, temp);
            File.Move(temp, target, true);
        }
        catch
        {
            try
            {
                File.Delete(temp);
            }
            catch (IOException)
            {
                // The file system is not cooperating; the original error is what matters
            }
            catch (UnauthorizedAccessException)
            {
                // The same
            }

            throw;
        }
    }

    /// <summary>
    ///     Tells the shell that a file was written, without letting a failing listener fail the tool.
    /// </summary>
    /// <param name="args">What was written.</param>
    private void RaiseFileWritten(FileWrittenEventArgs args)
    {
        try
        {
            _fileWritten(args);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The file is written; a listener that fails cannot undo that, and the tool must still answer
            _log.Record("file_written_listener", args.RelativePath, null, ToolCallLog.Failed);
        }
    }

    /// <summary>
    ///     Gets the folder of the extraction of a document: its name and a hash of its path, so two documents of one name
    ///     do not meet.
    /// </summary>
    /// <param name="relative">The path of the document below the project folder, with forward slashes.</param>
    /// <returns>The full path of the folder.</returns>
    private string FolderOf(string relative)
    {
        // Two spellings that differ in case are one document only on a file system that ignores case
        var key = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? relative.ToLowerInvariant() : relative;
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..12];
        var stem = new string(Path.GetFileNameWithoutExtension(relative).Where(char.IsAsciiLetterOrDigit).Take(24).ToArray());
        return Path.Combine(_documentFolder, string.IsNullOrEmpty(stem) ? hash : $"{stem}-{hash}");
    }

    /// <summary>
    ///     Counts the characters of a text file without keeping the text.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The number of characters, or 0 when there is no such file.</returns>
    private static async Task<long> CountCharactersAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            return 0;
        }

        using var reader = new StreamReader(path, Encoding.UTF8);
        var buffer = new char[8192];
        long total = 0;
        int read;
        while ((read = await reader.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false)) > 0)
        {
            total += read;
        }

        return total;
    }

    /// <summary>
    ///     Reads one window of a text file, without keeping the rest.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="offset">The number of characters to skip.</param>
    /// <param name="length">The most characters to read.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The characters, fewer when the file ends first.</returns>
    private static async Task<string> ReadWindowAsync(string path, int offset, int length, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(path, Encoding.UTF8);
        var buffer = new char[8192];
        var skipped = 0;
        while (skipped < offset)
        {
            var skip = await reader.ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, offset - skipped)), cancellationToken).ConfigureAwait(false);
            if (skip == 0)
            {
                return string.Empty;
            }

            skipped += skip;
        }

        var window = new StringBuilder();
        while (window.Length < length)
        {
            var read = await reader.ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, length - window.Length)), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            window.Append(buffer, 0, read);
        }

        return window.ToString();
    }

    /// <summary>
    ///     Reads a text file of an extraction.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The text, or <see langword="null" /> when there is no such file.</returns>
    private static async Task<string?> ReadAsync(string path, CancellationToken cancellationToken)
    {
        return File.Exists(path) ? await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false) : null;
    }

    /// <summary>
    ///     Cuts a text to a length and says so.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="limit">The most characters to keep.</param>
    /// <returns>The text, or its start and a note.</returns>
    private static string Truncate(string text, int limit)
    {
        return text.Length <= limit ? text : text[..limit] + "\n(cut)";
    }
}
