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

using System.Diagnostics;
using DemaConsulting.CanvasPilot.LoggingSubsystem;
using DemaConsulting.CanvasPilot.SettingsSubsystem;
using DemaConsulting.Speech.AudioSubsystem;
using DemaConsulting.Speech.ModelManagementSubsystem;
using DemaConsulting.Speech.SynthesisSubsystem;

namespace DemaConsulting.CanvasPilot.SpeechSubsystem;

/// <summary>
///     Reads the copilot's replies aloud with the text-to-speech model, its speaker setting, and the playback device
///     chosen in the settings. The texts it is given are queued and spoken by one worker, so the caller never waits for
///     audio; the speech engine is loaded once per model and setting combination and reused, because loading it is the
///     expensive step.
/// </summary>
/// <remarks>
///     <para>
///         <b>Streaming.</b> The speech library takes whole texts: a synthesis session speaks one text at a time,
///         synthesizes it sentence by sentence, and starts and stops the playback device for each text. The copilot
///         writes far faster than speech plays, so the speaker joins every text that is queued when the previous one
///         has been played into one text. The first sentence of a reply is therefore heard as soon as it is finished,
///         and a pause between texts happens only when the reply has not yet written its next sentence.
///     </para>
///     <para>
///         <b>Stopping.</b> <see cref="Stop" /> drops the queue, cancels the text that is playing, and asks the session to
///         stop, which clears the audio the device still holds, so the speech ends at once. It does not wait for any of
///         it, so it can be called from the user interface thread.
///     </para>
///     <para>
///         <b>Safety.</b> The speaker shares the check of the native speech files with dictation
///         (<see cref="DictationService.FindMissingNativeLibraries" />), because loading an engine without them can crash
///         the process. The spoken texts are never written to the log. The class is safe for concurrent use.
///     </para>
/// </remarks>
public sealed class ReplySpeaker : IReplySpeaker, IDisposable
{
    /// <summary>
    ///     The sentence that points the user at the application log from messages about failures that have details only
    ///     the log holds.
    /// </summary>
    private const string SeeLogHint = "The application log has more details.";

    /// <summary>
    ///     The notice shown once when the stored text-to-speech model is not one that this version knows.
    /// </summary>
    internal const string TtsModelReplacedMessage =
        "Your text-to-speech model was replaced in this version of CanvasPilot. "
        + "Choose a new one on the Speech page of the settings and download it.";

    /// <summary>
    ///     How long disposing waits for the playing text to end and for the session, the device, and the engine to be
    ///     released, so that a native call that does not return cannot keep the application open.
    /// </summary>
    private static readonly TimeSpan DisposeWait = TimeSpan.FromSeconds(10);

    /// <summary>
    ///     The settings that hold the model, its parameters, the playback device, and the choice of spoken replies.
    /// </summary>
    private readonly ISettingsService _settings;

    /// <summary>
    ///     Lists the models and loads the speech engine.
    /// </summary>
    private readonly ISpeechModelService _models;

    /// <summary>
    ///     Lists the speakers and creates the playback device.
    /// </summary>
    private readonly IAudioDeviceService _audio;

    /// <summary>
    ///     Names the native libraries that are missing from the application.
    /// </summary>
    private readonly Func<IReadOnlyList<string>> _findMissingRuntimeFiles;

    /// <summary>
    ///     The application log, or <see langword="null" /> for none.
    /// </summary>
    private readonly RollingFileLogger? _logger;

    /// <summary>
    ///     Guards the queue, the speaking state, the worker, the playing batch, the stored choice, and
    ///     <see cref="_disposed" />.
    /// </summary>
    private readonly Lock _stateLock = new();

    /// <summary>
    ///     Serializes the use of the engine, the session, and the device: speaking, preparing, and releasing them.
    /// </summary>
    private readonly SemaphoreSlim _resourceGate = new(1, 1);

    /// <summary>
    ///     The texts waiting to be spoken, oldest first.
    /// </summary>
    private readonly List<string> _queue = [];

    /// <summary>
    ///     Whether speech is playing or waiting to play.
    /// </summary>
    private bool _speaking;

    /// <summary>
    ///     Whether the worker that speaks the queue is running.
    /// </summary>
    private bool _workerRunning;

    /// <summary>
    ///     The worker that speaks the queue, or a completed task when none was started.
    /// </summary>
    private Task _worker = Task.CompletedTask;

    /// <summary>
    ///     Cancels the text that is being spoken, or <see langword="null" /> when none is.
    /// </summary>
    private CancellationTokenSource? _batchCancellation;

    /// <summary>
    ///     The session that is playing a text, or <see langword="null" />, which <see cref="Stop" /> asks to stop.
    /// </summary>
    private ISynthesisSession? _playingSession;

    /// <summary>
    ///     The choice of spoken replies when it could not be written to the settings, or <see langword="null" /> when the
    ///     settings hold it.
    /// </summary>
    private bool? _enabledOverride;

    /// <summary>
    ///     Whether the speaker has been disposed.
    /// </summary>
    private bool _disposed;

    /// <summary>
    ///     The loaded engine, or <see langword="null" />; used under <see cref="_resourceGate" />.
    /// </summary>
    private ISpeechSynthesizerEngine? _engine;

    /// <summary>
    ///     The model and parameters that <see cref="_engine" /> was loaded with.
    /// </summary>
    private string? _engineKey;

    /// <summary>
    ///     The session over <see cref="_device" />, kept between texts, or <see langword="null" />; used under
    ///     <see cref="_resourceGate" />.
    /// </summary>
    private ISynthesisSession? _session;

    /// <summary>
    ///     The playback device of <see cref="_session" />, or <see langword="null" />.
    /// </summary>
    private IAudioPlaybackDevice? _device;

    /// <summary>
    ///     The chosen device name that <see cref="_device" /> was created for.
    /// </summary>
    private string? _deviceName;

    /// <summary>
    ///     Creates a speaker over the settings in effect, the speech models, and the audio devices, which checks the
    ///     native speech files beside the running application.
    /// </summary>
    /// <param name="settings">The settings service; its current speech settings are read for every text.</param>
    /// <param name="models">Lists the speech models and loads the speech engine.</param>
    /// <param name="audio">Lists the speakers and creates the playback device.</param>
    /// <param name="logger">The application log, or <see langword="null" /> for none.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="settings" />, <paramref name="models" />, or <paramref name="audio" /> is <see langword="null" />.</exception>
    public ReplySpeaker(
        ISettingsService settings,
        ISpeechModelService models,
        IAudioDeviceService audio,
        RollingFileLogger? logger = null)
        : this(settings, models, audio, logger, null)
    {
    }

    /// <summary>
    ///     Creates a speaker whose check of the native speech files can be substituted, so that tests need neither the
    ///     files nor a native engine.
    /// </summary>
    /// <param name="settings">The settings service.</param>
    /// <param name="models">Lists the speech models and loads the speech engine.</param>
    /// <param name="audio">Lists the speakers and creates the playback device.</param>
    /// <param name="logger">The application log, or <see langword="null" /> for none.</param>
    /// <param name="findMissingRuntimeFiles">
    ///     Names the native files that are missing, an empty list when none is, or <see langword="null" /> for the check
    ///     of the files beside the running application.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="settings" />, <paramref name="models" />, or <paramref name="audio" /> is <see langword="null" />.</exception>
    internal ReplySpeaker(
        ISettingsService settings,
        ISpeechModelService models,
        IAudioDeviceService audio,
        RollingFileLogger? logger,
        Func<IReadOnlyList<string>>? findMissingRuntimeFiles)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(models);
        ArgumentNullException.ThrowIfNull(audio);

        _settings = settings;
        _models = models;
        _audio = audio;
        _logger = logger;
        _findMissingRuntimeFiles = findMissingRuntimeFiles
            ?? (() => DictationService.FindMissingNativeLibraries(AppContext.BaseDirectory));
    }

    /// <inheritdoc />
    public event EventHandler? SpeakingChanged;

    /// <inheritdoc />
    public event EventHandler<SpokenReplyAvailability>? SpeakingFailed;

    /// <inheritdoc />
    public bool IsEnabled
    {
        get
        {
            lock (_stateLock)
            {
                return _enabledOverride ?? _settings.Current.Speech.SpeakReplies;
            }
        }

        set
        {
            try
            {
                _settings.Update(current => current with { Speech = current.Speech with { SpeakReplies = value } });
                lock (_stateLock)
                {
                    _enabledOverride = null;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A settings file that cannot be written must not undo what the user just chose; the choice holds for
                // this session and is forgotten at exit.
                LogProblem("The choice of spoken replies could not be saved.", ex);
                lock (_stateLock)
                {
                    _enabledOverride = value;
                }
            }
        }
    }

    /// <inheritdoc />
    public bool IsSpeaking
    {
        get
        {
            lock (_stateLock)
            {
                return _speaking;
            }
        }
    }

    /// <inheritdoc />
    public SpokenReplyAvailability CheckAvailability()
    {
        return CheckAvailability(forgetReplaced: true);
    }

    /// <summary>
    ///     Does the work of <see cref="CheckAvailability()" /> for the public check, whose answer the user is shown, and
    ///     for the preparation, whose answer nobody sees.
    /// </summary>
    /// <param name="forgetReplaced">
    ///     Whether a stored model that a new version replaced is cleared, which is only right when the answer, the
    ///     one-time notice, reaches the user.
    /// </param>
    /// <returns>Whether replies can be read aloud, and why not.</returns>
    private SpokenReplyAvailability CheckAvailability(bool forgetReplaced)
    {
        try
        {
            var failure = CheckModelAndRuntime(_settings.Current.Speech, forgetReplaced);
            if (failure is not null)
            {
                return failure;
            }

            // The speakers are listed last because starting the audio system is the slowest of the checks.
            var devices = _audio.Enumerate();
            if (!devices.IsAvailable)
            {
                return NoSpeakers(devices.Problem);
            }

            return devices.PlaybackDevices.Count == 0
                ? NoSpeakers("No speakers or headphones were found.")
                : SpokenReplyAvailability.Ready;
        }
        catch (Exception ex)
        {
            // The check runs on the user interface thread when the toggle is turned on, so even a defect in one of the
            // services must end as a message and not as a crash.
            LogProblem("Checking whether replies can be read aloud failed.", ex);
            return new SpokenReplyAvailability(
                SpokenReplyAvailabilityReason.EngineUnavailable,
                $"Spoken replies could not be checked. {SeeLogHint}");
        }
    }

    /// <inheritdoc />
    public async Task<SpokenReplyAvailability> PrepareAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            // Preparing runs in the background and nobody shows its answer, so a replaced model is reported but not
            // forgotten: the stale choice stays until a check or a reply whose answer the user sees gives the notice.
            var availability = CheckAvailability(forgetReplaced: false);
            if (!availability.IsAvailable)
            {
                return availability;
            }

            await _resourceGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var lookup = await GetEngineAsync(_settings.Current.Speech, cancellationToken).ConfigureAwait(false);
                return lookup.Failure ?? SpokenReplyAvailability.Ready;
            }
            finally
            {
                _resourceGate.Release();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Preparing is a convenience that runs in the background; if it fails, the failure is logged and the user
            // finds out, with the reason, when the first reply is spoken.
            LogProblem("Preparing the speech engine for spoken replies failed.", ex);
            return EngineUnavailable($"Spoken replies could not be prepared. {SeeLogHint}");
        }
    }

    /// <inheritdoc />
    public void Speak(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var trimmed = text.Trim();
        if (trimmed.Length == 0)
        {
            return;
        }

        // Queue the text, and start the worker when none runs; a worker that runs picks the text up after the text it
        // is speaking
        bool started;
        lock (_stateLock)
        {
            if (_disposed)
            {
                return;
            }

            _queue.Add(trimmed);
            started = !_speaking;
            _speaking = true;
            if (!_workerRunning)
            {
                _workerRunning = true;
                _worker = Task.Run(RunWorkerAsync, CancellationToken.None);
            }
        }

        if (started)
        {
            RaiseSpeakingChanged();
        }
    }

    /// <inheritdoc />
    public void Stop()
    {
        // Step 1: drop the queue and take what is playing, so that nothing more is spoken
        CancellationTokenSource? cancellation;
        ISynthesisSession? playing;
        bool stopped;
        lock (_stateLock)
        {
            _queue.Clear();
            cancellation = _batchCancellation;
            playing = _playingSession;
            stopped = _speaking;
            _speaking = false;
        }

        // Step 2: cut off the text that is playing. The token ends the wait of the worker, and the session's own stop
        // clears the audio that the device still holds; neither is waited for, so the caller is never blocked.
        if (cancellation is not null)
        {
            try
            {
                _ = cancellation.CancelAsync();
            }
            catch (ObjectDisposedException)
            {
                // The text ended and its token was released in the meantime; there is nothing left to cut off.
            }
        }

        if (playing is not null)
        {
            _ = StopSessionAsync(playing);
        }

        if (stopped)
        {
            RaiseSpeakingChanged();
        }
    }

    /// <summary>
    ///     Stops the speech, releases the session, the playback device, and the engine, and refuses further texts. The
    ///     release is waited for, but for a bounded time.
    /// </summary>
    public void Dispose()
    {
        Task worker;
        lock (_stateLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            worker = _worker;
        }

        Stop();

        // The release is asynchronous and the interface of disposing the application is synchronous, so it runs on a
        // worker thread and is waited for here; the worker keeps this from deadlocking on the user interface thread
        var release = Task.Run(async () =>
        {
            await worker.ConfigureAwait(false);
            await _resourceGate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
            try
            {
                await DropSessionAsync().ConfigureAwait(false);
                await DisposeEngineAsync().ConfigureAwait(false);
            }
            finally
            {
                _resourceGate.Release();
            }
        }, CancellationToken.None);

        try
        {
            if (!release.Wait(DisposeWait, CancellationToken.None))
            {
                WriteLog(_logger, LogLevel.Warning, "Releasing the speech engine of spoken replies took too long; it was left running.");
            }
        }
        catch (AggregateException ex)
        {
            LogProblem("Releasing the speech engine of spoken replies failed.", ex);
        }
    }

    /// <summary>
    ///     Speaks the queue until it is empty: each round joins every text queued so far into one text, because the
    ///     library plays one text at a time and starts and stops the device for each, and then marks the speaker as no
    ///     longer speaking.
    /// </summary>
    /// <returns>A task that completes when the queue is empty or the speaker was disposed.</returns>
    private async Task RunWorkerAsync()
    {
        while (true)
        {
            // Step 1: take everything that is queued, or end the worker when nothing is
            string? text = null;
            CancellationTokenSource? cancellation = null;
            var ended = false;
            lock (_stateLock)
            {
                if (_disposed || _queue.Count == 0)
                {
                    _workerRunning = false;
                    ended = _speaking;
                    _speaking = false;
                }
                else
                {
                    text = string.Join(' ', _queue);
                    _queue.Clear();
                    cancellation = new CancellationTokenSource();
                    _batchCancellation = cancellation;
                }
            }

            if (text is null || cancellation is null)
            {
                if (ended)
                {
                    RaiseSpeakingChanged();
                }

                return;
            }

            // Step 2: speak it; the speaking reports its own failures, so nothing is expected to escape
            try
            {
                await SpeakBatchAsync(text, cancellation.Token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                LogProblem("Speaking a reply failed unexpectedly.", ex);
            }
            finally
            {
                lock (_stateLock)
                {
                    if (ReferenceEquals(_batchCancellation, cancellation))
                    {
                        _batchCancellation = null;
                    }
                }

                cancellation.Dispose();
            }
        }
    }

    /// <summary>
    ///     Speaks one text with the engine, session, and device for the settings in effect, loading or replacing them when
    ///     the choice changed, and reports a failure through <see cref="SpeakingFailed" /> unless the text was stopped.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="cancellationToken">Cancelled when the text is stopped.</param>
    /// <returns>A task that completes when the text was played, stopped, or failed.</returns>
    private async Task SpeakBatchAsync(string text, CancellationToken cancellationToken)
    {
        try
        {
            await _resourceGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Stopped while another use of the engine finished; nothing was played.
            return;
        }

        try
        {
            // Step 1: check the model and the native files before anything is loaded
            var speech = _settings.Current.Speech;
            var failure = CheckModelAndRuntime(speech, forgetReplaced: false);
            if (failure is not null)
            {
                // A replaced model is forgotten only when its notice is reported, so a text that was stopped in the
                // meantime does not lose the one-time notice
                if (failure.Reason == SpokenReplyAvailabilityReason.ModelReplaced && !cancellationToken.IsCancellationRequested)
                {
                    DictationService.ForgetReplacedModel(_settings, speech.TtsModelId, recognition: false, _logger);
                }

                ReportFailure(failure, cancellationToken);
                return;
            }

            // Step 2: get the engine, which is loaded only once for the model and its settings
            var lookup = await GetEngineAsync(speech, cancellationToken).ConfigureAwait(false);
            if (lookup.Engine is null)
            {
                ReportFailure(lookup.Failure ?? EngineUnavailable(SeeLogHint), cancellationToken);
                return;
            }

            // Step 3: play it through the session of the chosen device; a device that went stale when the hardware
            // changed is replaced once by a new one
            for (var attempt = 0; attempt < 2; attempt++)
            {
                var session = await GetSessionAsync(lookup.Engine, speech.PlaybackDevice, cancellationToken).ConfigureAwait(false);
                if (session.Session is null)
                {
                    ReportFailure(session.Failure ?? EngineUnavailable(SeeLogHint), cancellationToken);
                    return;
                }

                if (!await PlayAsync(session.Session, text, canRetry: attempt == 0, cancellationToken).ConfigureAwait(false))
                {
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The text was stopped while the engine or the session was being prepared.
        }
        catch (Exception ex)
        {
            LogProblem("Speaking a reply failed.", ex);
            ReportFailure(EngineUnavailable(SeeLogHint), cancellationToken);
        }
        finally
        {
            _resourceGate.Release();
        }
    }

    /// <summary>
    ///     Plays one text through a session and turns every way it can end into an outcome. The caller holds
    ///     <see cref="_resourceGate" />.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <param name="text">The text.</param>
    /// <param name="canRetry">Whether a stale device may be replaced and the text played again.</param>
    /// <param name="cancellationToken">Cancelled when the text is stopped.</param>
    /// <returns><see langword="true" /> when the text should be played again with a new device; otherwise <see langword="false" />.</returns>
    private async Task<bool> PlayAsync(ISynthesisSession session, string text, bool canRetry, CancellationToken cancellationToken)
    {
        lock (_stateLock)
        {
            _playingSession = session;
        }

        try
        {
            await session.SpeakAsync(text, cancellationToken).ConfigureAwait(false);
            return false;
        }
        catch (OperationCanceledException)
        {
            // Stopped by the user: silence is what was asked for.
            return false;
        }
        catch (AudioDeviceUnavailableException ex) when (canRetry)
        {
            // The device was created before the hardware changed and can no longer start; a new one is made
            LogProblem("The speakers could not be started; a new playback device is tried.", ex);
            await DropSessionAsync().ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is AudioDeviceUnavailableException or AudioDeviceInUseException)
        {
            LogProblem("The speakers could not be started.", ex);
            await DropSessionAsync().ConfigureAwait(false);
            ReportFailure(NoSpeakers(ex.Message), cancellationToken);
            return false;
        }
        catch (SynthesisSessionFaultedException ex)
        {
            // A faulted session can never speak again; the next text makes a new one
            LogProblem("The speech session failed.", ex);
            await DropSessionAsync().ConfigureAwait(false);
            ReportFailure(EngineUnavailable($"The speech engine stopped working. {SeeLogHint}"), cancellationToken);
            return false;
        }
        catch (Exception ex)
        {
            LogProblem("Playing a spoken reply failed.", ex);
            if (session.State == SynthesisSessionState.Faulted)
            {
                await DropSessionAsync().ConfigureAwait(false);
            }

            ReportFailure(EngineUnavailable(SeeLogHint), cancellationToken);
            return false;
        }
        finally
        {
            lock (_stateLock)
            {
                _playingSession = null;
            }
        }
    }

    /// <summary>
    ///     Checks that a text-to-speech model is chosen and installed and that the native speech files are present, which
    ///     must hold before an engine is loaded.
    /// </summary>
    /// <param name="speech">The speech settings in effect.</param>
    /// <param name="forgetReplaced">
    ///     Whether a stored model that a new version replaced is cleared. Only a caller whose answer reaches the user
    ///     clears it, so that the one-time notice is never lost to a check whose answer nobody sees.
    /// </param>
    /// <returns>Why replies cannot be read aloud, or <see langword="null" /> when these checks pass.</returns>
    private SpokenReplyAvailability? CheckModelAndRuntime(SpeechSettings speech, bool forgetReplaced)
    {
        // Step 1: a model must be chosen.
        if (string.IsNullOrWhiteSpace(speech.TtsModelId))
        {
            return new SpokenReplyAvailability(
                SpokenReplyAvailabilityReason.NoModelChosen,
                "No text-to-speech model is chosen. Choose and download one on the Speech page of the settings.");
        }

        // Step 2: the chosen model must be a text-to-speech model that is installed.
        var list = _models.Enumerate();
        if (!list.IsAvailable)
        {
            return new SpokenReplyAvailability(
                SpokenReplyAvailabilityReason.ModelNotInstalled,
                $"The speech models could not be listed. {list.Problem}");
        }

        var descriptor = list.Models.FirstOrDefault(model => string.Equals(model.Id, speech.TtsModelId, StringComparison.Ordinal));
        if (descriptor is null)
        {
            // A model that a catalog which could be read does not list at all was replaced by a new version of the
            // application. When the answer reaches the user the choice is cleared, so that the notice is given once and
            // the next check says that no model is chosen; otherwise the stale choice is kept until it does.
            if (forgetReplaced)
            {
                DictationService.ForgetReplacedModel(_settings, speech.TtsModelId, recognition: false, _logger);
            }

            return new SpokenReplyAvailability(SpokenReplyAvailabilityReason.ModelReplaced, TtsModelReplacedMessage);
        }

        if (descriptor.Role != SpeechModelRole.Synthesis || descriptor.State != SpeechModelState.Downloaded)
        {
            return new SpokenReplyAvailability(
                SpokenReplyAvailabilityReason.ModelNotInstalled,
                $"The text-to-speech model '{descriptor.DisplayName}' is not downloaded. Download it on the Speech page of the settings.");
        }

        // Step 3: the native files must be present, because loading the engine without them can crash the process.
        var missing = _findMissingRuntimeFiles();
        if (missing.Count > 0)
        {
            return new SpokenReplyAvailability(
                SpokenReplyAvailabilityReason.SpeechRuntimeMissing,
                $"The speech runtime is missing from this installation ({string.Join(", ", missing)}). "
                + "Reinstall CanvasPilot to hear replies.");
        }

        return null;
    }

    /// <summary>
    ///     Gets the engine for the chosen model and parameters, loading it when none is loaded or when the choice changed
    ///     since it was loaded. The caller holds <see cref="_resourceGate" />.
    /// </summary>
    /// <param name="speech">The speech settings in effect.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The engine, or why there is none.</returns>
    private async Task<EngineLookup> GetEngineAsync(SpeechSettings speech, CancellationToken cancellationToken)
    {
        lock (_stateLock)
        {
            if (_disposed)
            {
                return new EngineLookup(null, EngineUnavailable("Spoken replies have been shut down."));
            }
        }

        speech.ModelParameters.TryGetValue(speech.TtsModelId, out var stored);
        var key = DictationService.BuildEngineKey(speech.TtsModelId, stored);
        if (_engine is not null && string.Equals(key, _engineKey, StringComparison.Ordinal))
        {
            return new EngineLookup(_engine, null);
        }

        // The model or its settings changed: the session holds the engine, so both are released before the new one
        // is loaded
        await DropSessionAsync().ConfigureAwait(false);
        await DisposeEngineAsync().ConfigureAwait(false);

        var stopwatch = Stopwatch.StartNew();
        var result = await Task.Run(
            () => _models.LoadSynthesizerAsync(speech.TtsModelId, stored, cancellationToken),
            cancellationToken).ConfigureAwait(false);
        if (result.Engine is null || !result.IsLoaded)
        {
            var failure = result.Status == SynthesizerLoadStatus.ModelNotInstalled
                ? new SpokenReplyAvailability(
                    SpokenReplyAvailabilityReason.ModelNotInstalled,
                    $"{result.Problem} Download it on the Speech page of the settings.")
                : EngineUnavailable($"{result.Problem} {SeeLogHint}");
            return new EngineLookup(null, failure);
        }

        _engine = result.Engine;
        _engineKey = key;
        WriteLog(_logger, LogLevel.Info, $"Speech engine of spoken replies loaded in {stopwatch.ElapsedMilliseconds} ms.");
        return new EngineLookup(_engine, null);
    }

    /// <summary>
    ///     Gets the session for the chosen playback device, creating the device and the session when there is none, when
    ///     the device changed, or when the session can no longer speak. The caller holds <see cref="_resourceGate" />.
    /// </summary>
    /// <param name="engine">The engine.</param>
    /// <param name="deviceName">The chosen device name; empty for the system default.</param>
    /// <param name="cancellationToken">Cancels the creation.</param>
    /// <returns>The session, or why there is none.</returns>
    private async Task<SessionLookup> GetSessionAsync(ISpeechSynthesizerEngine engine, string? deviceName, CancellationToken cancellationToken)
    {
        var name = deviceName ?? string.Empty;
        if (_session is not null
            && _session.State != SynthesisSessionState.Faulted
            && string.Equals(_deviceName, name, StringComparison.Ordinal))
        {
            return new SessionLookup(_session, null);
        }

        // Step 1: release a session of another device, and create the device that was chosen
        await DropSessionAsync().ConfigureAwait(false);
        var playback = _audio.CreatePlaybackDevice(name);
        if (playback.Device is null)
        {
            return new SessionLookup(null, NoSpeakers(playback.Problem));
        }

        // Step 2: bind a session of the engine to the device
        ISynthesisSession session;
        try
        {
            session = await engine.CreateSessionAsync(playback.Device, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            ReleaseDevice(playback.Device);
            throw;
        }
        catch (SynthesisEngineBusyException ex)
        {
            ReleaseDevice(playback.Device);
            LogProblem("The speech engine was still busy with an earlier session.", ex);
            return new SessionLookup(null, EngineUnavailable("Spoken replies are still finishing the last reply. Try again."));
        }
        catch (Exception ex)
        {
            ReleaseDevice(playback.Device);
            LogProblem("Creating a speech session failed.", ex);
            return new SessionLookup(null, EngineUnavailable(ex.Message));
        }

        if (!session.IsAvailable)
        {
            await DisposeSessionAsync(session).ConfigureAwait(false);
            ReleaseDevice(playback.Device);
            return new SessionLookup(null, EngineUnavailable("The speech engine could not create a session."));
        }

        _session = session;
        _device = playback.Device;
        _deviceName = name;
        return new SessionLookup(session, null);
    }

    /// <summary>
    ///     Asks a session that is playing to stop, logging a failure instead of letting it reach the caller.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <returns>A task that completes when the session has stopped or the failure was logged.</returns>
    private async Task StopSessionAsync(ISynthesisSession session)
    {
        try
        {
            await Task.Run(() => session.StopAsync(CancellationToken.None), CancellationToken.None).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // The session was released in the meantime, which stopped it.
        }
        catch (Exception ex)
        {
            LogProblem("Stopping the speech failed.", ex);
        }
    }

    /// <summary>
    ///     Releases the kept session and its device, if there are any. The caller holds <see cref="_resourceGate" />.
    /// </summary>
    /// <returns>A task that completes when they are released.</returns>
    private async Task DropSessionAsync()
    {
        var session = _session;
        var device = _device;
        _session = null;
        _device = null;
        _deviceName = null;
        if (session is not null)
        {
            await DisposeSessionAsync(session).ConfigureAwait(false);
        }

        ReleaseDevice(device);
    }

    /// <summary>
    ///     Releases a session; a failure is only logged.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <returns>A task that completes when the session is released.</returns>
    private async Task DisposeSessionAsync(ISynthesisSession session)
    {
        try
        {
            await session.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // The session is being replaced or the application is closing; a failure to free it is worth a log entry
            // but not worth stopping for.
            LogProblem("Releasing the speech session failed.", ex);
        }
    }

    /// <summary>
    ///     Releases a playback device when it holds resources of its own; a failure is only logged.
    /// </summary>
    /// <param name="device">The device, or <see langword="null" />.</param>
    private void ReleaseDevice(IAudioPlaybackDevice? device)
    {
        try
        {
            (device as IDisposable)?.Dispose();
        }
        catch (Exception ex)
        {
            LogProblem("Releasing the playback device failed.", ex);
        }
    }

    /// <summary>
    ///     Releases the loaded engine, if there is one. The caller holds <see cref="_resourceGate" />.
    /// </summary>
    /// <returns>A task that completes when the engine is released.</returns>
    private async Task DisposeEngineAsync()
    {
        var engine = _engine;
        _engine = null;
        _engineKey = null;
        if (engine is null)
        {
            return;
        }

        try
        {
            await engine.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // The engine is being replaced or the application is closing; a failure to free native memory is worth a
            // log entry but not worth stopping for.
            LogProblem("Releasing the speech engine of spoken replies failed.", ex);
        }
    }

    /// <summary>
    ///     Reports a failure to speak, unless the text was stopped, and drops the texts that wait, because they would
    ///     fail the same way.
    /// </summary>
    /// <param name="failure">Why the text could not be spoken.</param>
    /// <param name="cancellationToken">The token of the text, which tells whether it was stopped.</param>
    private void ReportFailure(SpokenReplyAvailability failure, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        lock (_stateLock)
        {
            _queue.Clear();
        }

        try
        {
            SpeakingFailed?.Invoke(this, failure);
        }
        catch (Exception ex)
        {
            // A handler runs on the worker thread here, where nothing would catch its failure.
            LogProblem("A handler of a failure of spoken replies failed.", ex);
        }
    }

    /// <summary>
    ///     Raises <see cref="SpeakingChanged" />; a failure of a handler is logged.
    /// </summary>
    private void RaiseSpeakingChanged()
    {
        try
        {
            SpeakingChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            // The event can be raised on the worker thread, where nothing would catch the failure of a handler.
            LogProblem("A handler of the speaking state failed.", ex);
        }
    }

    /// <summary>
    ///     Creates the availability for an engine that cannot be used.
    /// </summary>
    /// <param name="detail">What went wrong.</param>
    /// <returns>The availability.</returns>
    private static SpokenReplyAvailability EngineUnavailable(string detail)
    {
        return new SpokenReplyAvailability(
            SpokenReplyAvailabilityReason.EngineUnavailable,
            $"Replies could not be read aloud. {detail}".TrimEnd());
    }

    /// <summary>
    ///     Creates the availability for speakers that cannot be used.
    /// </summary>
    /// <param name="detail">What went wrong, or <see langword="null" />.</param>
    /// <returns>The availability.</returns>
    private static SpokenReplyAvailability NoSpeakers(string? detail)
    {
        var message = string.IsNullOrWhiteSpace(detail) ? AudioDeviceService.NoSpeakersMessage : detail.Trim();
        return new SpokenReplyAvailability(
            SpokenReplyAvailabilityReason.NoPlaybackDevice,
            $"{message} Connect speakers or headphones and choose them on the Speech page of the settings.");
    }

    /// <summary>
    ///     Writes a warning to the log when there is one; logging never fails the caller.
    /// </summary>
    /// <param name="message">The message. It never contains spoken text.</param>
    /// <param name="exception">The failure.</param>
    private void LogProblem(string message, Exception exception)
    {
        WriteLog(_logger, LogLevel.Warning, message, exception);
    }

    /// <summary>
    ///     Writes a log entry when there is a log; logging never fails the caller.
    /// </summary>
    /// <param name="logger">The application log, or <see langword="null" /> for none.</param>
    /// <param name="level">The severity.</param>
    /// <param name="message">The message. It never contains spoken text.</param>
    /// <param name="exception">The failure, or <see langword="null" />.</param>
    private static void WriteLog(RollingFileLogger? logger, LogLevel level, string message, Exception? exception = null)
    {
        try
        {
            logger?.Log(level, message, exception);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort: diagnostics must not make a speech problem worse.
        }
    }

    /// <summary>
    ///     The result of looking for an engine: the engine, or why there is none.
    /// </summary>
    /// <param name="Engine">The engine, or <see langword="null" />.</param>
    /// <param name="Failure">Why there is no engine, or <see langword="null" />.</param>
    private readonly record struct EngineLookup(ISpeechSynthesizerEngine? Engine, SpokenReplyAvailability? Failure);

    /// <summary>
    ///     The result of looking for a session: the session, or why there is none.
    /// </summary>
    /// <param name="Session">The session, or <see langword="null" />.</param>
    /// <param name="Failure">Why there is no session, or <see langword="null" />.</param>
    private readonly record struct SessionLookup(ISynthesisSession? Session, SpokenReplyAvailability? Failure);
}
