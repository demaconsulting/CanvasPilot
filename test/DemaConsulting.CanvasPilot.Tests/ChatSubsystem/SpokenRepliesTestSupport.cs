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

using DemaConsulting.CanvasPilot.SpeechSubsystem;

namespace DemaConsulting.CanvasPilot.Tests;

/// <summary>
///     A reply speaker that plays nothing: it records the texts it is given and the stops, keeps the choice in memory,
///     and lets a test set its availability, start and end its speaking, and report a failure.
/// </summary>
internal sealed class FakeReplySpeaker : IReplySpeaker
{
    /// <summary>
    ///     The texts given to <see cref="Speak" />, which a turn may give from a worker thread.
    /// </summary>
    private readonly List<string> _spoken = [];

    /// <summary>
    ///     Whether speech plays.
    /// </summary>
    private volatile bool _speaking;

    /// <summary>
    ///     The number of stops.
    /// </summary>
    private int _stops;

    /// <inheritdoc />
    public event EventHandler? SpeakingChanged;

    /// <inheritdoc />
    public event EventHandler<SpokenReplyAvailability>? SpeakingFailed;

    /// <inheritdoc />
    public bool IsEnabled { get; set; }

    /// <inheritdoc />
    public bool IsSpeaking => _speaking;

    /// <summary>
    ///     Gets or sets what <see cref="CheckAvailability" /> and <see cref="PrepareAsync" /> answer.
    /// </summary>
    public SpokenReplyAvailability Availability { get; set; } = SpokenReplyAvailability.Ready;

    /// <summary>
    ///     Gets a copy of the texts given to <see cref="Speak" />, in order.
    /// </summary>
    public IReadOnlyList<string> Spoken
    {
        get
        {
            lock (_spoken)
            {
                return [.. _spoken];
            }
        }
    }

    /// <summary>
    ///     Gets how many times <see cref="Stop" /> was called.
    /// </summary>
    public int Stops => Volatile.Read(ref _stops);

    /// <summary>
    ///     Gets how many times <see cref="PrepareAsync" /> was called.
    /// </summary>
    public int Preparations { get; private set; }

    /// <summary>
    ///     Gets or sets a value indicating whether a text given to <see cref="Speak" /> starts the speaking state.
    /// </summary>
    public bool SpeakStartsSpeaking { get; set; }

    /// <inheritdoc />
    public SpokenReplyAvailability CheckAvailability()
    {
        return Availability;
    }

    /// <inheritdoc />
    public Task<SpokenReplyAvailability> PrepareAsync(CancellationToken cancellationToken = default)
    {
        Preparations++;
        return Task.FromResult(Availability);
    }

    /// <inheritdoc />
    public void Speak(string text)
    {
        lock (_spoken)
        {
            _spoken.Add(text);
        }

        if (SpeakStartsSpeaking)
        {
            SetSpeaking(true);
        }
    }

    /// <inheritdoc />
    public void Stop()
    {
        Interlocked.Increment(ref _stops);
        SetSpeaking(false);
    }

    /// <summary>
    ///     Changes the speaking state and announces it, on the calling thread.
    /// </summary>
    /// <param name="speaking">Whether speech plays.</param>
    public void SetSpeaking(bool speaking)
    {
        if (_speaking == speaking)
        {
            return;
        }

        _speaking = speaking;
        SpeakingChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    ///     Reports a failure to speak, on the calling thread.
    /// </summary>
    /// <param name="failure">Why speaking failed.</param>
    public void Fail(SpokenReplyAvailability failure)
    {
        SpeakingFailed?.Invoke(this, failure);
    }
}
