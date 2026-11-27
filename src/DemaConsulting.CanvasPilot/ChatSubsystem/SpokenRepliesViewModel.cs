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

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DemaConsulting.CanvasPilot.LoggingSubsystem;
using DemaConsulting.CanvasPilot.SpeechSubsystem;

namespace DemaConsulting.CanvasPilot.ChatSubsystem;

/// <summary>
///     The view model of the speaker button of the chat panel and of the notice that says what to set up: whether the
///     copilot's replies are read aloud, the Stop button that the speaker button becomes while speech plays, and the
///     feeding of the replies, sentence by sentence as they stream, to the reply speaker.
/// </summary>
/// <remarks>
///     <para>
///         <b>The toggle.</b> Turning it on first checks that replies can be read aloud; when they cannot, it stays off
///         and <see cref="SetupMessage" /> says what to set up, with a command that asks for the Speech page of the
///         settings. The choice is kept by the speaker in the settings, so it is remembered between sessions. While
///         speech plays the button is a Stop button: using it stops the speech and leaves the toggle on.
///     </para>
///     <para>
///         <b>Replies.</b> The panel gives each reply of a live turn as it grows (<see cref="UpdateReply" />) and when it
///         ends (<see cref="EndReply" />). Each reply has its own <see cref="SpokenReplyText" />, which is always fed so
///         that it knows where code starts and ends; its finished sentences go to the speaker only while the toggle is
///         on, the turn was not silenced, and the user is not holding the talk control, because the microphone would hear
///         them. A reply that ends normally speaks its last sentence; a stopped or failed reply drops it.
///     </para>
///     <para>
///         <b>Interruptions.</b> <see cref="StopSpeaking" /> stops the speech and silences the rest of the turn;
///         <see cref="BeginTurn" />, for a message that was sent, stops the speech and lets the next turn be spoken.
///     </para>
///     <para>
///         The speaker raises its events on any thread; they are posted to the thread that created the view model, or
///         handled at once when it had no synchronization context (in tests). The class is owned by the user interface
///         thread.
///     </para>
/// </remarks>
public sealed class SpokenRepliesViewModel : ObservableObject, IDisposable
{
    /// <summary>
    ///     The name of the speaker button for screen readers while it is a toggle; its state says whether it is on.
    /// </summary>
    public const string ToggleName = "Read replies aloud";

    /// <summary>
    ///     The name and the tooltip of the speaker button while speech plays.
    /// </summary>
    public const string StopName = "Stop speaking";

    /// <summary>
    ///     The tooltip of the speaker button while it is on.
    /// </summary>
    public const string OnToolTip = "Read the copilot's replies aloud (on)";

    /// <summary>
    ///     The tooltip of the speaker button while it is off.
    /// </summary>
    public const string OffToolTip = "Read the copilot's replies aloud (off)";

    /// <summary>
    ///     The speaker that reads the replies aloud and keeps the choice.
    /// </summary>
    private readonly IReplySpeaker _speaker;

    /// <summary>
    ///     The application log, or <see langword="null" /> for none.
    /// </summary>
    private readonly RollingFileLogger? _logger;

    /// <summary>
    ///     The thread context that the events of the speaker are posted to, or <see langword="null" /> without one.
    /// </summary>
    private readonly SynchronizationContext? _context;

    /// <summary>
    ///     The converter and the length already given of each reply that is followed, by reply.
    /// </summary>
    private readonly Dictionary<object, ReplyProgress> _replies = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     Whether the toggle is on.
    /// </summary>
    private bool _isOn;

    /// <summary>
    ///     Whether speech plays, as last reported by the speaker.
    /// </summary>
    private bool _isSpeaking;

    /// <summary>
    ///     Whether the rest of the turn is not spoken, because the user stopped the speech.
    /// </summary>
    private bool _silenced;

    /// <summary>
    ///     What to set up before replies can be read aloud, or an empty string.
    /// </summary>
    private string _setupMessage = string.Empty;

    /// <summary>
    ///     Whether the view model was disposed.
    /// </summary>
    private bool _disposed;

    /// <summary>
    ///     Initializes a new instance of the <see cref="SpokenRepliesViewModel" /> class with the toggle as the user last
    ///     left it.
    /// </summary>
    /// <param name="speaker">The speaker that reads the replies aloud and keeps the choice.</param>
    /// <param name="logger">The application log, or <see langword="null" /> for none.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="speaker" /> is <see langword="null" />.</exception>
    public SpokenRepliesViewModel(IReplySpeaker speaker, RollingFileLogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(speaker);

        _speaker = speaker;
        _logger = logger;
        _context = SynchronizationContext.Current;
        _isOn = speaker.IsEnabled;
        _isSpeaking = speaker.IsSpeaking;
        OpenSpeechSettingsCommand = new RelayCommand(OpenSpeechSettings);
        DismissSetupCommand = new RelayCommand(() => SetupMessage = string.Empty);
        _speaker.SpeakingChanged += OnSpeakingChanged;
        _speaker.SpeakingFailed += OnSpeakingFailed;
    }

    /// <summary>
    ///     Raised when the user asks, from the notice, to open the Speech page of the settings. The window shell handles
    ///     it.
    /// </summary>
    public event EventHandler? OpenSpeechSettingsRequested;

    /// <summary>
    ///     Gets or sets a value indicating whether the copilot's replies are read aloud. Setting it to
    ///     <see langword="true" /> when replies cannot be read aloud leaves it off and fills <see cref="SetupMessage" />;
    ///     setting it to <see langword="false" /> while speech plays stops the speech and leaves it on. Each refusal is
    ///     announced, so that a toggle bound to it returns to the state that holds.
    /// </summary>
    public bool IsOn
    {
        get => _isOn;
        set
        {
            // While speech plays the button is a Stop button: it stops the speech and the toggle stays on
            if (!value && _isSpeaking)
            {
                StopSpeaking();
                AnnounceToggleLater();
                return;
            }

            if (value == _isOn)
            {
                return;
            }

            // Turning it on when replies cannot be read aloud says what to set up instead
            if (value && !CanTurnOn())
            {
                AnnounceToggleLater();
                return;
            }

            _isOn = value;
            _speaker.IsEnabled = value;
            SetupMessage = string.Empty;
            if (!value)
            {
                _speaker.Stop();
            }

            AnnounceToggle();
            if (value)
            {
                _ = PrepareAsync();
            }
        }
    }

    /// <summary>
    ///     Gets a value indicating whether speech plays, which makes the speaker button a Stop button.
    /// </summary>
    public bool IsSpeaking => _isSpeaking;

    /// <summary>
    ///     Gets or sets a value indicating whether the user holds the talk control, while which nothing new is spoken
    ///     because the microphone would hear it.
    /// </summary>
    public bool IsListening { get; set; }

    /// <summary>
    ///     Gets the name of the speaker button for screen readers: <see cref="StopName" /> while speech plays, and
    ///     <see cref="ToggleName" /> otherwise.
    /// </summary>
    public string ButtonName => _isSpeaking ? StopName : ToggleName;

    /// <summary>
    ///     Gets the tooltip of the speaker button, which says what it does now.
    /// </summary>
    public string ToolTip
    {
        get
        {
            if (_isSpeaking)
            {
                return StopName;
            }

            return _isOn ? OnToolTip : OffToolTip;
        }
    }

    /// <summary>
    ///     Gets a value indicating whether the button shows the stop icon: speech plays.
    /// </summary>
    public bool ShowStopIcon => _isSpeaking;

    /// <summary>
    ///     Gets a value indicating whether the button shows the icon of a speaker that is on.
    /// </summary>
    public bool ShowSpeakerOnIcon => _isOn && !_isSpeaking;

    /// <summary>
    ///     Gets a value indicating whether the button shows the icon of a speaker that is off.
    /// </summary>
    public bool ShowSpeakerOffIcon => !_isOn && !_isSpeaking;

    /// <summary>
    ///     Gets what to set up before replies can be read aloud, or an empty string when there is nothing to say.
    /// </summary>
    public string SetupMessage
    {
        get => _setupMessage;
        private set
        {
            if (SetProperty(ref _setupMessage, value))
            {
                OnPropertyChanged(nameof(HasSetupMessage));
            }
        }
    }

    /// <summary>
    ///     Gets a value indicating whether the notice of what to set up is shown.
    /// </summary>
    public bool HasSetupMessage => _setupMessage.Length > 0;

    /// <summary>
    ///     Gets the command that closes the notice and raises <see cref="OpenSpeechSettingsRequested" />.
    /// </summary>
    public IRelayCommand OpenSpeechSettingsCommand { get; }

    /// <summary>
    ///     Gets the command that closes the notice.
    /// </summary>
    public IRelayCommand DismissSetupCommand { get; }

    /// <summary>
    ///     Gives the text that a reply of a live turn has so far. Only what was added since the last call is new; the
    ///     sentences that it finishes are spoken while the toggle is on, the turn was not silenced, and the user does
    ///     not hold the talk control.
    /// </summary>
    /// <param name="reply">The reply, which identifies it; it is only compared, never read.</param>
    /// <param name="textSoFar">The whole Markdown text of the reply so far, which only grows.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
    public void UpdateReply(object reply, string textSoFar)
    {
        ArgumentNullException.ThrowIfNull(reply);
        ArgumentNullException.ThrowIfNull(textSoFar);

        if (!_replies.TryGetValue(reply, out var progress))
        {
            progress = new ReplyProgress();
            _replies[reply] = progress;
        }

        if (textSoFar.Length <= progress.Given)
        {
            return;
        }

        var piece = textSoFar[progress.Given..];
        progress.Given = textSoFar.Length;
        SpeakAll(progress.Text.Append(piece));
    }

    /// <summary>
    ///     Ends a reply: a reply that was completed speaks what it still holds; a reply that was stopped or failed drops
    ///     its unfinished sentence. The reply is then forgotten.
    /// </summary>
    /// <param name="reply">The reply.</param>
    /// <param name="completed">Whether the reply ended normally.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="reply" /> is <see langword="null" />.</exception>
    public void EndReply(object reply, bool completed)
    {
        ArgumentNullException.ThrowIfNull(reply);

        if (!_replies.Remove(reply, out var progress))
        {
            return;
        }

        var rest = progress.Text.Finish();
        if (completed)
        {
            SpeakAll(rest);
        }
    }

    /// <summary>
    ///     Starts a new turn because a message was sent: the speech of the last one stops, the replies of the last turn are
    ///     forgotten, and the replies of the new turn are spoken again.
    /// </summary>
    public void BeginTurn()
    {
        _speaker.Stop();
        _silenced = false;
        _replies.Clear();
    }

    /// <summary>
    ///     Stops the speech at once and does not speak the rest of the turn; the next message that is sent is spoken
    ///     again. It is used by the Stop button, the talk control, the Stop of the turn, and a change of the project.
    /// </summary>
    public void StopSpeaking()
    {
        _silenced = true;
        _speaker.Stop();
    }

    /// <summary>
    ///     Loads the speech engine ahead of the first reply when the toggle is on, so that the first sentence is not
    ///     delayed. A failure is logged, never thrown; the user is told what is wrong when a reply is spoken.
    /// </summary>
    /// <returns>A task that completes when the preparation has finished.</returns>
    public async Task PrepareAsync()
    {
        if (!_isOn)
        {
            return;
        }

        try
        {
            await _speaker.PrepareAsync();
        }
        catch (OperationCanceledException)
        {
            // Preparing was given up; the first reply loads the engine instead
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            WriteLog($"Preparing spoken replies failed: {ex.GetType().Name}.");
        }
    }

    /// <summary>
    ///     Stops listening to the speaker and stops the speech.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _speaker.SpeakingChanged -= OnSpeakingChanged;
        _speaker.SpeakingFailed -= OnSpeakingFailed;
        _speaker.Stop();
        _replies.Clear();
    }

    /// <summary>
    ///     Checks that replies can be read aloud before the toggle is turned on, and says what to set up when they cannot.
    /// </summary>
    /// <returns><see langword="true" /> when replies can be read aloud.</returns>
    private bool CanTurnOn()
    {
        var availability = _speaker.CheckAvailability();
        if (availability.IsAvailable)
        {
            return true;
        }

        SetupMessage = availability.Message;
        return false;
    }

    /// <summary>
    ///     Gives finished sentences to the speaker when they are to be spoken now.
    /// </summary>
    /// <param name="sentences">The sentences.</param>
    private void SpeakAll(IReadOnlyList<string> sentences)
    {
        if (!_isOn || _silenced || IsListening || _disposed)
        {
            return;
        }

        foreach (var sentence in sentences)
        {
            _speaker.Speak(sentence);
        }
    }

    /// <summary>
    ///     Closes the notice and asks for the Speech page of the settings.
    /// </summary>
    private void OpenSpeechSettings()
    {
        SetupMessage = string.Empty;
        OpenSpeechSettingsRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    ///     Follows the speaker: the button becomes Stop while speech plays and the toggle again when it ends.
    /// </summary>
    /// <param name="sender">The speaker.</param>
    /// <param name="e">Nothing.</param>
    private void OnSpeakingChanged(object? sender, EventArgs e)
    {
        Post(() =>
        {
            var speaking = _speaker.IsSpeaking;
            if (speaking == _isSpeaking)
            {
                return;
            }

            _isSpeaking = speaking;
            OnPropertyChanged(nameof(IsSpeaking));
            AnnounceToggle();
        });
    }

    /// <summary>
    ///     Shows what went wrong when a reply could not be spoken, with the way to the Speech page.
    /// </summary>
    /// <param name="sender">The speaker.</param>
    /// <param name="e">Why the reply could not be spoken.</param>
    private void OnSpeakingFailed(object? sender, SpokenReplyAvailability e)
    {
        Post(() => SetupMessage = e.Message);
    }

    /// <summary>
    ///     Announces everything that follows the toggle and the speaking state.
    /// </summary>
    private void AnnounceToggle()
    {
        OnPropertyChanged(nameof(IsOn));
        OnPropertyChanged(nameof(ButtonName));
        OnPropertyChanged(nameof(ToolTip));
        OnPropertyChanged(nameof(ShowStopIcon));
        OnPropertyChanged(nameof(ShowSpeakerOnIcon));
        OnPropertyChanged(nameof(ShowSpeakerOffIcon));
    }

    /// <summary>
    ///     Announces the toggle after the change that a bound control is making has finished, so that a refused change is
    ///     undone in the control; without a thread context the announcement is made at once.
    /// </summary>
    private void AnnounceToggleLater()
    {
        if (_context is null)
        {
            AnnounceToggle();
        }
        else
        {
            _context.Post(_ => AnnounceToggle(), null);
        }
    }

    /// <summary>
    ///     Runs an action on the thread of the view model, at once when the caller is on it or there is none.
    /// </summary>
    /// <param name="action">The action.</param>
    private void Post(Action action)
    {
        if (_context is null || SynchronizationContext.Current == _context)
        {
            RunUnlessDisposed(action);
        }
        else
        {
            _context.Post(_ => RunUnlessDisposed(action), null);
        }
    }

    /// <summary>
    ///     Runs an action unless the view model was disposed.
    /// </summary>
    /// <param name="action">The action.</param>
    private void RunUnlessDisposed(Action action)
    {
        if (!_disposed)
        {
            action();
        }
    }

    /// <summary>
    ///     Writes a warning to the log when there is one; logging never fails the caller.
    /// </summary>
    /// <param name="message">The message. It never contains the text of a reply.</param>
    private void WriteLog(string message)
    {
        try
        {
            _logger?.Log(LogLevel.Warning, message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort: diagnostics must not stop the conversation.
        }
    }

    /// <summary>
    ///     What is known of one reply that is followed: its converter and how much of its text was given to it.
    /// </summary>
    private sealed class ReplyProgress
    {
        /// <summary>
        ///     Gets the converter of the reply.
        /// </summary>
        public SpokenReplyText Text { get; } = new();

        /// <summary>
        ///     Gets or sets how many characters of the reply were given to the converter.
        /// </summary>
        public int Given { get; set; }
    }
}
