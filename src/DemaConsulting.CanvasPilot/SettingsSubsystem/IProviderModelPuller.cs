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

namespace DemaConsulting.CanvasPilot.SettingsSubsystem;

/// <summary>
///     The outcome of asking an Ollama server to download a model.
/// </summary>
/// <param name="Succeeded"><see langword="true" /> when the server has the model now.</param>
/// <param name="Message">One sentence for the user that says what happened and, on a failure, what to do.</param>
public sealed record ModelPullResult(bool Succeeded, string Message);

/// <summary>
///     Asks the Ollama server that the settings describe to download a model. The Settings subsystem owns this
///     interface so that the settings page can offer a Pull model button without depending on the subsystem that
///     implements it.
/// </summary>
public interface IProviderModelPuller
{
    /// <summary>
    ///     Downloads a model to the Ollama server of the settings.
    /// </summary>
    /// <param name="settings">The AI provider choices, which may not have been saved yet.</param>
    /// <param name="model">The name of the model, such as <c>gemma3:4b</c>.</param>
    /// <param name="progress">Receives one short sentence about how far the download is; may be <see langword="null" />.</param>
    /// <param name="cancellationToken">A token that cancels the download.</param>
    /// <returns>The outcome; a download that fails is a result, not an exception.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    Task<ModelPullResult> PullAsync(
        AiProviderSettings settings,
        string model,
        IProgress<string>? progress,
        CancellationToken cancellationToken = default);
}
