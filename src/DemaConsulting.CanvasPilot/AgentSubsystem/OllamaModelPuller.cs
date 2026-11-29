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

using System.Globalization;
using DemaConsulting.CanvasPilot.SettingsSubsystem;
using OllamaSharp;

namespace DemaConsulting.CanvasPilot.AgentSubsystem;

/// <summary>
///     The <see cref="IProviderModelPuller" /> that asks a real Ollama server, through the OllamaSharp client, to download a
///     model (<c>/api/pull</c>).
/// </summary>
/// <remarks>
///     A download has no time limit of its own, because a model is many gigabytes; only the caller ends it, and the server
///     keeps the part that arrived so that a later pull resumes. Every failure of the conversation is a result with a
///     sentence for the user; only a cancellation by the caller is an exception. The puller holds no state and is safe for
///     concurrent use.
/// </remarks>
public sealed class OllamaModelPuller : IProviderModelPuller
{
    /// <summary>The number of bytes in a megabyte, for the sentence about the progress.</summary>
    private const double BytesPerMegabyte = 1024d * 1024d;

    /// <summary>The handler that carries the requests; <see langword="null" /> for the real network.</summary>
    private readonly HttpMessageHandler? _handler;

    /// <summary>
    ///     Initializes a new instance of the <see cref="OllamaModelPuller" /> class.
    /// </summary>
    /// <param name="handler">
    ///     The handler that carries the requests, which lets a test stand in for the server; the real network when
    ///     <see langword="null" />. The puller never disposes it.
    /// </param>
    public OllamaModelPuller(HttpMessageHandler? handler = null)
    {
        _handler = handler;
    }

    /// <inheritdoc />
    public async Task<ModelPullResult> PullAsync(
        AiProviderSettings settings,
        string model,
        IProgress<string>? progress,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(model);

        if (!Uri.TryCreate(settings.OllamaEndpoint, UriKind.Absolute, out var endpoint))
        {
            return new ModelPullResult(false, "The Ollama endpoint is not a valid address.");
        }

        try
        {
            using var http = _handler is null ? new HttpClient() : new HttpClient(_handler, disposeHandler: false);
            http.BaseAddress = endpoint;
            http.Timeout = Timeout.InfiniteTimeSpan;
            var client = new OllamaApiClient(http);
            await foreach (var response in client.PullModelAsync(model, cancellationToken).ConfigureAwait(false))
            {
                if (response is not null)
                {
                    progress?.Report(Describe(response.Status, response.Completed, response.Total));
                }
            }

            return new ModelPullResult(true, $"Downloaded {model}.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The server is gone, refused the name, or ran out of room: the user needs the sentence, not a crash
            return new ModelPullResult(false, $"Ollama could not download {model}: {ex.Message}");
        }
    }

    /// <summary>
    ///     Words the progress of one step of the download.
    /// </summary>
    /// <param name="status">What the server is doing, such as <c>pulling manifest</c>; may be <see langword="null" />.</param>
    /// <param name="completed">The bytes that arrived for the step.</param>
    /// <param name="total">The bytes of the step; zero when the server does not say.</param>
    /// <returns>One short sentence.</returns>
    private static string Describe(string? status, long completed, long total)
    {
        var text = string.IsNullOrWhiteSpace(status) ? "Downloading" : status.Trim();
        if (total <= 0)
        {
            return text;
        }

        var percent = Math.Min(100d, 100d * completed / total);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{text}: {percent:0}% of {total / BytesPerMegabyte:0} MB");
    }
}
