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

using System.Net;
using DemaConsulting.CanvasPilot.AgentSubsystem;
using DemaConsulting.CanvasPilot.SettingsSubsystem;

namespace DemaConsulting.CanvasPilot.Tests;

/// <summary>
///     Unit tests for <see cref="OllamaModelPuller" />, the real <see cref="IProviderModelPuller" />, against a stand-in
///     HTTP handler that plays the Ollama server's <c>/api/pull</c>.
/// </summary>
public sealed class OllamaModelPullerTests
{
    /// <summary>The settings that point at the stand-in server.</summary>
    private static readonly AiProviderSettings Settings = new() { Provider = AiProviderKind.Ollama, OllamaEndpoint = "http://ollama.test:11434" };

    /// <summary>
    ///     Test that a pull that the server completes is a success, that it posts to the pull address, and that the
    ///     progress of the download is reported.
    /// </summary>
    [Fact]
    public async Task OllamaModelPuller_Pull_ServerCompletes_SucceedsAndReportsProgress()
    {
        // Arrange: a server that streams a step with a size and then success
        var handler = new StubOllamaHandler(_ => StubOllamaHandler.Reply(
            HttpStatusCode.OK,
            "{\"status\":\"pulling abc\",\"total\":2097152,\"completed\":1048576}\n{\"status\":\"success\"}\n"));
        var reports = new List<string>();
        var puller = new OllamaModelPuller(handler);

        // Act
        var result = await puller.PullAsync(Settings, "beta:1b", new SyncProgress(reports), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.Succeeded);
        Assert.Equal((HttpMethod.Post, "/api/pull"), Assert.Single(handler.Requests));
        Assert.Contains("pulling abc: 50% of 2 MB", reports);
    }

    /// <summary>
    ///     Test that a server that refuses the connection is a failure with a sentence, not an exception.
    /// </summary>
    [Fact]
    public async Task OllamaModelPuller_Pull_ServerRefuses_FailsWithASentence()
    {
        // Arrange
        var puller = new OllamaModelPuller(new StubOllamaHandler(_ => throw new HttpRequestException("Connection refused.")));

        // Act
        var result = await puller.PullAsync(Settings, "beta:1b", null, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Contains("beta:1b", result.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A progress that records each report where it happens, so that a test need not wait for a thread.
    /// </summary>
    /// <param name="reports">Receives the reports.</param>
    private sealed class SyncProgress(List<string> reports) : IProgress<string>
    {
        /// <inheritdoc />
        public void Report(string value)
        {
            reports.Add(value);
        }
    }
}
