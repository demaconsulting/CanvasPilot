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
using System.Globalization;
using DemaConsulting.CanvasPilot.LoggingSubsystem;
using DemaConsulting.CanvasPilot.SettingsSubsystem;
using DemaConsulting.CanvasPilot.SpeechSubsystem;
using DemaConsulting.Speech.AudioSubsystem;
using DemaConsulting.Speech.ModelManagementSubsystem;
using DemaConsulting.Speech.SynthesisSubsystem;
using NSubstitute;

namespace DemaConsulting.CanvasPilot.Tests;

/// <summary>
///     A synthesis session that a test drives by hand: it records the texts it is asked to speak, can hold a text "playing"
///     until the test releases it or the speech is stopped, can fail the next texts, and counts stops and disposals. It
///     plays no audio.
/// </summary>
internal sealed class FakeSynthesisSession : ISynthesisSession
{
    /// <summary>
    ///     Guards the text that is playing and the hold.
    /// </summary>
    private readonly Lock _gate = new();

    /// <summary>
    ///     Completes when the text that is playing ends, or <see langword="null" /> when none plays.
    /// </summary>
    private TaskCompletionSource? _playing;

    /// <summary>
    ///     Whether a text is held playing until <see cref="Release" /> or a stop.
    /// </summary>
    private bool _hold;

    /// <summary>
    ///     The number of stops.
    /// </summary>
    private int _stops;

    /// <summary>
    ///     The number of disposals.
    /// </summary>
    private int _disposals;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FakeSynthesisSession" /> class.
    /// </summary>
    /// <param name="device">The playback device the session was bound to.</param>
    public FakeSynthesisSession(IAudioPlaybackDevice device)
    {
        Device = device;
    }

    /// <summary>
    ///     Gets the playback device the session was bound to.
    /// </summary>
    public IAudioPlaybackDevice Device { get; }

    /// <summary>
    ///     Gets or sets a value indicating whether the session claims to be usable.
    /// </summary>
    public bool IsAvailable { get; set; } = true;

    /// <inheritdoc />
    public SynthesisSessionState State { get; set; } = SynthesisSessionState.Created;

    /// <summary>
    ///     Gets the texts the session was asked to speak, in order.
    /// </summary>
    public ConcurrentQueue<string> Texts { get; } = new();

    /// <summary>
    ///     Gets the failures that the next texts throw, one per text, in order.
    /// </summary>
    public ConcurrentQueue<Exception> Failures { get; } = new();

    /// <summary>
    ///     Gets how many times the session was stopped.
    /// </summary>
    public int Stops => Volatile.Read(ref _stops);

    /// <summary>
    ///     Gets how many times the session was disposed.
    /// </summary>
    public int Disposals => Volatile.Read(ref _disposals);

    /// <summary>
    ///     Gets a value indicating whether a text is playing now.
    /// </summary>
    public bool IsPlaying
    {
        get
        {
            lock (_gate)
            {
                return _playing is { Task.IsCompleted: false };
            }
        }
    }

    /// <summary>
    ///     Never raised by this fake; the accessors are empty so that the unused event is not a warning.
    /// </summary>
    public event EventHandler<SessionStateChangedEventArgs>? StateChanged
    {
        add
        {
            // The fake never reports its state changes, so there is nothing to subscribe to.
        }

        remove
        {
            // See the add accessor.
        }
    }

    /// <summary>
    ///     Makes the next texts play until <see cref="Release" /> or a stop.
    /// </summary>
    public void Hold()
    {
        lock (_gate)
        {
            _hold = true;
        }
    }

    /// <summary>
    ///     Ends the text that is playing normally and plays the next texts at once.
    /// </summary>
    public void Release()
    {
        lock (_gate)
        {
            _hold = false;
            _playing?.TrySetResult();
        }
    }

    /// <inheritdoc />
    public async Task SpeakAsync(string text, CancellationToken cancellationToken = default)
    {
        Texts.Enqueue(text);
        if (Failures.TryDequeue(out var failure))
        {
            if (failure is SynthesisSessionFaultedException)
            {
                State = SynthesisSessionState.Faulted;
            }

            throw failure;
        }

        TaskCompletionSource playing;
        lock (_gate)
        {
            State = SynthesisSessionState.Running;
            if (!_hold)
            {
                State = SynthesisSessionState.Stopped;
                return;
            }

            playing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _playing = playing;
        }

        await using var registration = cancellationToken.Register(() => playing.TrySetCanceled(cancellationToken));
        try
        {
            await playing.Task;
        }
        finally
        {
            State = SynthesisSessionState.Stopped;
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<SynthesizedSpeech>> SynthesizeAsync(string text, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("The fake session only speaks.");
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _stops);
        lock (_gate)
        {
            _playing?.TrySetCanceled(CancellationToken.None);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        Interlocked.Increment(ref _disposals);
        State = SynthesisSessionState.Disposed;
        lock (_gate)
        {
            _playing?.TrySetCanceled(CancellationToken.None);
        }

        return ValueTask.CompletedTask;
    }
}

/// <summary>
///     A synthesizer engine that creates <see cref="FakeSynthesisSession" />s and remembers them.
/// </summary>
internal sealed class FakeSynthesizerEngine : ISpeechSynthesizerEngine
{
    /// <summary>
    ///     The sessions created so far.
    /// </summary>
    private readonly ConcurrentQueue<FakeSynthesisSession> _sessions = new();

    /// <summary>
    ///     Gets or sets a value indicating whether the engine claims to be usable.
    /// </summary>
    public bool IsAvailable { get; set; } = true;

    /// <summary>
    ///     Gets the sessions created so far, in order.
    /// </summary>
    public IReadOnlyList<FakeSynthesisSession> Sessions => [.. _sessions];

    /// <summary>
    ///     Gets or sets what is done to each new session before it is returned, with the number of sessions created before
    ///     it.
    /// </summary>
    public Action<FakeSynthesisSession, int>? ConfigureSession { get; set; }

    /// <summary>
    ///     Gets or sets the exception that <see cref="CreateSessionAsync" /> throws, or <see langword="null" />.
    /// </summary>
    public Exception? CreateFailure { get; set; }

    /// <summary>
    ///     Gets a value indicating whether the engine was disposed.
    /// </summary>
    public bool Disposed { get; private set; }

    /// <inheritdoc />
    public Task<ISynthesisSession> CreateSessionAsync(IAudioPlaybackDevice device, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (CreateFailure is not null)
        {
            throw CreateFailure;
        }

        var session = new FakeSynthesisSession(device);
        ConfigureSession?.Invoke(session, _sessions.Count);
        _sessions.Enqueue(session);
        return Task.FromResult<ISynthesisSession>(session);
    }

    /// <inheritdoc />
    public Task SpeakAsync(IAudioPlaybackDevice device, string text, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("The fake engine speaks through sessions only.");
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<SynthesizedSpeech>> SynthesizeAsync(string text, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("The fake engine speaks through sessions only.");
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        Disposed = true;
        return ValueTask.CompletedTask;
    }
}

/// <summary>
///     A playback device that plays nothing: it counts starts, stops, and the samples written to it, has nothing pending,
///     and can be made to refuse to start, as a device does that was created before the hardware changed.
/// </summary>
internal sealed class RecordingPlaybackDevice : IAudioPlaybackDevice, IDisposable
{
    /// <summary>
    ///     The number of starts.
    /// </summary>
    private int _starts;

    /// <summary>
    ///     The number of stops.
    /// </summary>
    private int _stops;

    /// <summary>
    ///     The number of samples written.
    /// </summary>
    private long _samples;

    /// <summary>
    ///     Initializes a new instance of the <see cref="RecordingPlaybackDevice" /> class.
    /// </summary>
    /// <param name="name">The name the device was created for; empty for the system default.</param>
    public RecordingPlaybackDevice(string name = "")
    {
        Name = name;
    }

    /// <summary>
    ///     Gets the name the device was created for; empty for the system default.
    /// </summary>
    public string Name { get; }

    /// <inheritdoc />
    public bool IsAvailable => true;

    /// <inheritdoc />
    public int ChannelCount => 1;

    /// <inheritdoc />
    public int SampleRate => 16000;

    /// <inheritdoc />
    public long PendingSampleCount => 0;

    /// <summary>
    ///     Gets or sets the exception that <see cref="Start" /> throws, or <see langword="null" />.
    /// </summary>
    public Exception? StartFailure { get; set; }

    /// <summary>
    ///     Gets how many times the device was started.
    /// </summary>
    public int Starts => Volatile.Read(ref _starts);

    /// <summary>
    ///     Gets how many times the device was stopped.
    /// </summary>
    public int Stops => Volatile.Read(ref _stops);

    /// <summary>
    ///     Gets how many samples were written to the device.
    /// </summary>
    public long SamplesWritten => Interlocked.Read(ref _samples);

    /// <summary>
    ///     Gets a value indicating whether the device was disposed.
    /// </summary>
    public bool Disposed { get; private set; }

    /// <inheritdoc />
    public void Start()
    {
        if (StartFailure is not null)
        {
            throw StartFailure;
        }

        Interlocked.Increment(ref _starts);
    }

    /// <inheritdoc />
    public void Stop()
    {
        Interlocked.Increment(ref _stops);
    }

    /// <inheritdoc />
    public void Write(IReadOnlyList<float> samples)
    {
        Interlocked.Add(ref _samples, samples.Count);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Disposed = true;
    }
}

/// <summary>
///     A synthesis backend written in managed code, so that the speech library's real synthesis pipeline can run without
///     a native speech runtime or a downloaded model: it records what it is asked to say and answers with a short
///     silence for each word.
/// </summary>
internal sealed class FakeSynthesisBackend : ISynthesisBackend
{
    /// <summary>
    ///     The samples of silence for each word: one hundredth of a second at 16 kHz.
    /// </summary>
    private const int SamplesPerWord = 160;

    /// <summary>
    ///     Gets the texts and the speaker numbers the backend was asked for, in order.
    /// </summary>
    public ConcurrentQueue<(string Text, int SpeakerId)> Generated { get; } = new();

    /// <inheritdoc />
    public int SampleRate => 16000;

    /// <inheritdoc />
    public BackendAudio Generate(string text, float speed, int speakerId)
    {
        Generated.Enqueue((text, speakerId));
        var words = Math.Max(1, text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length);
        return new BackendAudio(new float[words * SamplesPerWord], SampleRate);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        // The fake holds nothing to release.
    }
}

/// <summary>
///     A text-to-speech model written in managed code whose backend is a <see cref="FakeSynthesisBackend" />, with a
///     <c>speaker</c> choice that selects the speaker number.
/// </summary>
/// <param name="id">The model identifier.</param>
internal sealed class FakeSynthesisModel(string id) : ISynthesisModel
{
    /// <summary>
    ///     The identifier of the parameter that chooses the speaker.
    /// </summary>
    public const string SpeakerParameter = "speaker";

    /// <summary>
    ///     The number of backends that were created, which is the number of engines that were loaded.
    /// </summary>
    private int _backendsCreated;

    /// <summary>
    ///     Gets the backend that the engine of the model uses.
    /// </summary>
    public FakeSynthesisBackend Backend { get; } = new();

    /// <summary>
    ///     Gets how many times an engine of the model was loaded.
    /// </summary>
    public int BackendsCreated => Volatile.Read(ref _backendsCreated);

    /// <inheritdoc />
    public string Id { get; } = id;

    /// <inheritdoc />
    public string DisplayName { get; } = $"Fake voice {id}";

    /// <inheritdoc />
    public SpeechModelRole Role => SpeechModelRole.Synthesis;

    /// <inheritdoc />
    public IReadOnlyList<ISpeechModelParameter> Parameters { get; } =
    [
        new ChoiceParameter(
            SpeakerParameter,
            "Speaker",
            "Which voice speaks.",
            [new ChoiceParameterOption("0", "First"), new ChoiceParameterOption("1", "Second")],
            "0"),
    ];

    /// <inheritdoc />
    public SpeechModelAudioTagSupport AudioTagSupport => default;

    /// <inheritdoc />
    public SpeechModelDownloadDescriptor DownloadDescriptor => SpeechTestData.DownloadDescriptor;

    /// <inheritdoc />
    public AudioFormat PreferredAudioFormat => AudioFormat.Mono(16000);

    /// <inheritdoc />
    public ISynthesisBackend CreateBackend(string installedModelDirectory)
    {
        Interlocked.Increment(ref _backendsCreated);
        return Backend;
    }

    /// <inheritdoc />
    public int ResolveSpeakerId(IReadOnlyDictionary<string, object>? parameterValues)
    {
        return parameterValues is not null
               && parameterValues.TryGetValue(SpeakerParameter, out var value)
               && int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var speaker)
            ? speaker
            : 0;
    }
}

/// <summary>
///     Everything a reply speaker test needs, wired together over substitutes: settings with a chosen text-to-speech
///     model and speakers, a model service that lists the model as installed and loads <see cref="FakeSynthesizerEngine" />s,
///     an audio service with one set of speakers that creates <see cref="RecordingPlaybackDevice" />s, and the native
///     speech files reported present.
/// </summary>
internal sealed class ReplySpeakerHarness
{
    /// <summary>
    ///     The engines that were loaded.
    /// </summary>
    private readonly ConcurrentQueue<FakeSynthesizerEngine> _engines = new();

    /// <summary>
    ///     The devices that were created.
    /// </summary>
    private readonly ConcurrentQueue<RecordingPlaybackDevice> _devices = new();

    /// <summary>
    ///     The number of loads.
    /// </summary>
    private int _loads;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ReplySpeakerHarness" /> class with everything available.
    /// </summary>
    public ReplySpeakerHarness()
    {
        Settings.Current = new AppSettings { Speech = new SpeechSettings { TtsModelId = "tts-one", PlaybackDevice = "Speakers A" } };
        ListInstalled();

        Models.LoadSynthesizerAsync(Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, string>?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                Interlocked.Increment(ref _loads);
                LastModelId = call.ArgAt<string>(0);
                LastParameters = call.ArgAt<IReadOnlyDictionary<string, string>?>(1);
                if (LoadFailure is not null)
                {
                    return Task.FromResult(LoadFailure);
                }

                var engine = new FakeSynthesizerEngine();
                ConfigureEngine?.Invoke(engine);
                _engines.Enqueue(engine);
                return Task.FromResult(SynthesizerLoadResult.Success(engine));
            });

        Audio.Enumerate().Returns(_ => new AudioDeviceSnapshot([], [SpeechTestData.Playback("Speakers A")]));
        Audio.CreatePlaybackDevice(Arg.Any<string?>()).Returns(call =>
        {
            if (DeviceResult is not null)
            {
                return DeviceResult;
            }

            var device = new RecordingPlaybackDevice(call.ArgAt<string?>(0) ?? string.Empty);
            _devices.Enqueue(device);
            return new PlaybackDeviceResult(device);
        });
    }

    /// <summary>
    ///     Gets the settings service.
    /// </summary>
    public FakeSettingsService Settings { get; } = new();

    /// <summary>
    ///     Gets the model service substitute.
    /// </summary>
    public ISpeechModelService Models { get; } = Substitute.For<ISpeechModelService>();

    /// <summary>
    ///     Gets the audio service substitute.
    /// </summary>
    public IAudioDeviceService Audio { get; } = Substitute.For<IAudioDeviceService>();

    /// <summary>
    ///     Gets the engines that were loaded, in order.
    /// </summary>
    public IReadOnlyList<FakeSynthesizerEngine> Engines => [.. _engines];

    /// <summary>
    ///     Gets the playback devices that were created, in order.
    /// </summary>
    public IReadOnlyList<RecordingPlaybackDevice> Devices => [.. _devices];

    /// <summary>
    ///     Gets or sets what is done to each engine before it is handed out.
    /// </summary>
    public Action<FakeSynthesizerEngine>? ConfigureEngine { get; set; }

    /// <summary>
    ///     Gets or sets the failure that every load reports instead of an engine, or <see langword="null" />.
    /// </summary>
    public SynthesizerLoadResult? LoadFailure { get; set; }

    /// <summary>
    ///     Gets or sets the result that the audio service gives for a playback device instead of a recording device, or
    ///     <see langword="null" />.
    /// </summary>
    public PlaybackDeviceResult? DeviceResult { get; set; }

    /// <summary>
    ///     Gets how many times an engine was asked for.
    /// </summary>
    public int Loads => Volatile.Read(ref _loads);

    /// <summary>
    ///     Gets the model identifier that the last load was given.
    /// </summary>
    public string? LastModelId { get; private set; }

    /// <summary>
    ///     Gets the stored parameters that the last load was given.
    /// </summary>
    public IReadOnlyDictionary<string, string>? LastParameters { get; private set; }

    /// <summary>
    ///     Gets or sets the native files that the speaker finds missing.
    /// </summary>
    public IReadOnlyList<string> MissingRuntimeFiles { get; set; } = [];

    /// <summary>
    ///     Makes the model service list the chosen model with the given state and role.
    /// </summary>
    /// <param name="state">The install state.</param>
    /// <param name="role">The model's role.</param>
    public void ListInstalled(SpeechModelState state = SpeechModelState.Downloaded, SpeechModelRole role = SpeechModelRole.Synthesis)
    {
        // The list is built before it is given, because building it configures substitutes of its own
        var list = new SpeechModelList([SpeechTestData.Descriptor("tts-one", role, state)]);
        Models.Enumerate().Returns(list);
    }

    /// <summary>
    ///     Creates the speaker over the wired substitutes.
    /// </summary>
    /// <param name="logger">The application log, or <see langword="null" /> for none.</param>
    /// <returns>The speaker.</returns>
    public ReplySpeaker CreateSpeaker(RollingFileLogger? logger = null)
    {
        return new ReplySpeaker(Settings, Models, Audio, logger, () => MissingRuntimeFiles);
    }

    /// <summary>
    ///     Gets all the sessions of all the engines, in order.
    /// </summary>
    /// <returns>The sessions.</returns>
    public IReadOnlyList<FakeSynthesisSession> AllSessions()
    {
        return [.. Engines.SelectMany(engine => engine.Sessions)];
    }

    /// <summary>
    ///     Waits until a condition holds, polling it, and fails when it does not hold in time.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <param name="what">What is waited for, for the failure message.</param>
    /// <returns>A task that completes when the condition holds.</returns>
    public static async Task WaitUntilAsync(Func<bool> condition, string what)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, $"Timed out waiting for {what}.");
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
    }
}
