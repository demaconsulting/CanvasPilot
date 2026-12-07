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

namespace DemaConsulting.CanvasPilot.SpeechSubsystem;

/// <summary>
///     Why replies can or cannot be read aloud right now. Each reason has its own user-readable message, because what
///     the user must do about it differs.
/// </summary>
public enum SpokenReplyAvailabilityReason
{
    /// <summary>Replies can be read aloud.</summary>
    Available,

    /// <summary>No text-to-speech model is chosen on the Speech page of the settings.</summary>
    NoModelChosen,

    /// <summary>The chosen text-to-speech model is not installed, is of the wrong kind, or cannot be listed.</summary>
    ModelNotInstalled,

    /// <summary>The application is missing the native files that run the speech engine.</summary>
    SpeechRuntimeMissing,

    /// <summary>No speakers or headphones can be used.</summary>
    NoPlaybackDevice,

    /// <summary>The model is installed, but its speech engine could not be started or could not speak.</summary>
    EngineUnavailable,

    /// <summary>
    ///     The stored text-to-speech model is not one that this version of the application knows, because a new version
    ///     replaced the models; the stored choice was cleared so that the user is told once.
    /// </summary>
    ModelReplaced,
}

/// <summary>
///     Whether replies can be read aloud, and when they cannot, why and what the user can do about it.
/// </summary>
/// <param name="Reason">Why replies can or cannot be read aloud.</param>
/// <param name="Message">
///     The explanation for the user, which names the next step; an empty string when replies can be read aloud.
/// </param>
public sealed record SpokenReplyAvailability(SpokenReplyAvailabilityReason Reason, string Message = "")
{
    /// <summary>
    ///     Gets a value indicating whether replies can be read aloud.
    /// </summary>
    public bool IsAvailable => Reason == SpokenReplyAvailabilityReason.Available;

    /// <summary>
    ///     Gets the availability of a speaker that can read replies aloud.
    /// </summary>
    public static SpokenReplyAvailability Ready { get; } = new(SpokenReplyAvailabilityReason.Available);
}

/// <summary>
///     Reads the copilot's replies aloud: it speaks the texts it is given, one after the other, with the text-to-speech
///     model, the speaker (a setting of the model), and the playback device chosen on the Speech page of the settings,
///     and it stops at once when asked. It also keeps the user's choice of whether replies are read aloud.
/// </summary>
/// <remarks>
///     The speaker never plays audio on the caller's thread: <see cref="Speak" /> queues the text and returns at once.
///     Every state in which speech cannot work, such as no model, no speakers, or missing native speech files, is a
///     result or an event with an explanation, never an exception. The texts are never written to the log. All
///     members are safe for concurrent use.
/// </remarks>
public interface IReplySpeaker
{
    /// <summary>
    ///     Raised when <see cref="IsSpeaking" /> changed. It may be raised on any thread, so a handler that updates the
    ///     user interface must marshal to the interface thread.
    /// </summary>
    event EventHandler? SpeakingChanged;

    /// <summary>
    ///     Raised when speaking a text failed at run time, for example because the model is no longer installed or the
    ///     speakers were unplugged, with the explanation for the user. It may be raised on any thread. The texts that
    ///     were waiting are dropped.
    /// </summary>
    event EventHandler<SpokenReplyAvailability>? SpeakingFailed;

    /// <summary>
    ///     Gets or sets a value indicating whether the user chose to have replies read aloud. The choice is stored in the
    ///     settings, so it is remembered between sessions; when the settings cannot be written it is kept for this
    ///     session only. The speaker itself speaks whatever it is given; the caller decides from this choice whether to
    ///     give it anything.
    /// </summary>
    bool IsEnabled { get; set; }

    /// <summary>
    ///     Gets a value indicating whether speech is playing or waiting to play: true from the first <see cref="Speak" />
    ///     until the last queued text has been played, or until <see cref="Stop" />.
    /// </summary>
    bool IsSpeaking { get; }

    /// <summary>
    ///     Says whether replies can be read aloud with the speech settings in effect, without loading the speech engine.
    ///     It checks, in this order, that a text-to-speech model is chosen and installed, that the native speech files are
    ///     present, and that speakers or headphones can be used.
    /// </summary>
    /// <returns>The availability, with an explanation when replies cannot be read aloud.</returns>
    SpokenReplyAvailability CheckAvailability();

    /// <summary>
    ///     Loads the speech engine ahead of time, so that the first reply is not delayed by it. Nothing is loaded when
    ///     replies cannot be read aloud, and a failure is returned, never thrown.
    /// </summary>
    /// <param name="cancellationToken">Cancels the preparation.</param>
    /// <returns>Whether replies can be read aloud after the preparation, with the reason when they cannot.</returns>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken" /> is cancelled.</exception>
    Task<SpokenReplyAvailability> PrepareAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Queues a text to be spoken after the texts already queued and returns at once; the text is spoken on a worker
    ///     thread. A text that is empty or only white space is ignored. A failure is reported through
    ///     <see cref="SpeakingFailed" />.
    /// </summary>
    /// <param name="text">The words to speak, with no Markdown or other markup.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text" /> is <see langword="null" />.</exception>
    void Speak(string text);

    /// <summary>
    ///     Stops the speech at once: the queued texts are dropped and the playing text is cut off. It returns at once and
    ///     does nothing when nothing is spoken. Texts given afterwards are spoken as usual.
    /// </summary>
    void Stop();
}
