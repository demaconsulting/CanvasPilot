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

using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using DemaConsulting.CanvasPilot.ComposerSubsystem;

namespace DemaConsulting.CanvasPilot.ChatSubsystem;

/// <summary>
///     The chat panel: the transcript of the messages that were sent above the message being composed, with the button
///     that listens while it is held and the button that sends. It is made to be placed in a column of the window and
///     knows nothing of the window around it.
/// </summary>
/// <remarks>
///     <para>
///         <b>Hold to talk.</b> The talk button listens for exactly as long as the user holds it: pressing the pointer on it
///         starts listening and captures the pointer, so that letting go anywhere ends it; releasing the pointer, losing the
///         capture (the window was deactivated, the button was disabled, a dialog opened), losing the keyboard focus, or
///         releasing the space or the enter key all end listening. The view keeps one flag for "the button is held", so
///         that these ways of ending do not end it twice and the repeats of a held key start it only once. The rules of
///         what listening does are the composer's.
///     </para>
///     <para>
///         <b>Transcript.</b> The list shows one row per sent message, part of the answer, tool, and notice through the
///         application's view locator, and follows the latest row: whenever the content or the height of the list changes
///         (rows are restored or added, a reply grows, the panel is laid out for the first time) while the reader is at the
///         end, it scrolls to the end again, so a project opens at its latest message. A reader who scrolls up stops the
///         following and keeps the place; scrolling back to the end, sending a message, showing another conversation,
///         showing the panel again, or a change of the layout that leaves the reader at the end follows again. Following
///         is decided from the scroll changes themselves, because restored rows are added before
///         the list has a size, when scrolling to the end at once does nothing. The banner
///         of the readiness of the copilot, the indicator that it works, and the Stop button are bound to the view model.
///         <b>Pictures.</b> The composer's editing control gets the panel's
///         provider of chip pictures, so that mark chips show the area around the mark.
///     </para>
///     <para>
///         The panel prepares dictation, and the spoken replies when they are on, when it is shown, so the first press and
///         the first reply do not wait for an engine to load. The speaker button beside the talk button is an ordinary
///         toggle bound to the view model, so the keyboard and screen readers use it like any other. It holds no state
///         besides the flag and the view model it follows. User interface thread only.
///     </para>
/// </remarks>
public sealed partial class ChatPanelView : UserControl
{
    /// <summary>
    ///     How far from the end, in device independent pixels, the reader may be and still count as at the end: about a
    ///     line, so that rounding of the layout and a small nudge do not stop the following.
    /// </summary>
    private const double FollowTolerance = 24;

    /// <summary>
    ///     The view model whose transcript is followed, or <see langword="null" /> before there is one.
    /// </summary>
    private ChatPanelViewModel? _viewModel;

    /// <summary>
    ///     The spoken replies whose toggle the speaker button follows, or <see langword="null" /> when there are none.
    /// </summary>
    private SpokenRepliesViewModel? _spokenReplies;

    /// <summary>
    ///     Whether the transcript keeps its latest row in view; false while the reader has scrolled up to read.
    /// </summary>
    private bool _followLatest = true;

    /// <summary>
    ///     Whether the talk button is held down, so that listening is started and ended once for each hold.
    /// </summary>
    private bool _holding;

    /// <summary>
    ///     The composer whose dictation the panel follows, or <see langword="null" /> before there is one.
    /// </summary>
    private ComposerViewModel? _composer;

    /// <summary>
    ///     Where dictation was when the composer last changed.
    /// </summary>
    private DictationState _lastDictationState;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ChatPanelView" /> class.
    /// </summary>
    public ChatPanelView()
    {
        InitializeComponent();

        // Tunnel and bubble both: the button handles the press itself, and the hold must not depend on who handled it
        HoldToTalkButton.AddHandler(PointerPressedEvent, OnTalkPointerPressed, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        HoldToTalkButton.AddHandler(PointerReleasedEvent, OnTalkPointerReleased, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        HoldToTalkButton.AddHandler(PointerCaptureLostEvent, OnTalkPointerCaptureLost, RoutingStrategies.Direct, handledEventsToo: true);
        HoldToTalkButton.AddHandler(KeyDownEvent, OnTalkKeyDown, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        HoldToTalkButton.AddHandler(KeyUpEvent, OnTalkKeyUp, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        HoldToTalkButton.LostFocus += OnTalkLostFocus;

        // Enter sends the message, and Shift+Enter (or any other modifier) writes a new line in it
        ComposerView.AddHandler(KeyDownEvent, OnComposerKeyDown, RoutingStrategies.Tunnel);

        // The transcript follows its latest row unless the reader scrolled up
        TranscriptScroll.ScrollChanged += OnTranscriptScrollChanged;
    }

    /// <summary>
    ///     Sends the message when Enter is pressed on its own and the message can be sent; in every other case the editing
    ///     control gets the key, so a line break is written.
    /// </summary>
    /// <param name="sender">The editing control.</param>
    /// <param name="e">The key event.</param>
    private void OnComposerKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && _viewModel?.SendCommand.CanExecute(null) == true)
        {
            e.Handled = true;
            _viewModel.SendCommand.Execute(null);
        }
    }

    /// <summary>
    ///     Gets a value indicating whether the talk button is held down now.
    /// </summary>
    public bool IsTalkHeld => _holding;

    /// <inheritdoc />
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        // Follow the transcript of the new view model, and give the editing control the pictures of the chips
        if (_viewModel is not null)
        {
            _viewModel.Transcript.CollectionChanged -= OnTranscriptChanged;
        }

        // Another conversation is shown from its latest row
        _followLatest = true;
        _viewModel = DataContext as ChatPanelViewModel;

        // The speaker button follows the toggle of the spoken replies of the new view model
        if (_spokenReplies is not null)
        {
            _spokenReplies.PropertyChanged -= OnSpokenRepliesChanged;
        }

        _spokenReplies = _viewModel?.SpokenReplies;
        if (_spokenReplies is not null)
        {
            _spokenReplies.PropertyChanged += OnSpokenRepliesChanged;
        }
        // After dictation the message gets the keyboard focus, so that Enter sends it
        if (_composer is not null)
        {
            _composer.PropertyChanged -= OnComposerChanged;
        }

        _composer = _viewModel?.Composer;
        if (_composer is not null)
        {
            _lastDictationState = _composer.DictationState;
            _composer.PropertyChanged += OnComposerChanged;
        }

        if (_viewModel is not null)
        {
            _viewModel.Transcript.CollectionChanged += OnTranscriptChanged;
            ComposerView.ThumbnailProvider = _viewModel.Thumbnails;
        }
        else
        {
            ComposerView.ThumbnailProvider = null;
        }
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        // A panel that is shown again starts at the latest row: its content and height may be as they were, so no change
        // of the scroll viewer would bring it there
        _followLatest = true;
        TranscriptScroll.ScrollToEnd();

        // Load the speech engine now so that the first press of the talk button does not wait for it, and find out whether
        // the copilot can be used so that the banner is right from the start
        if (_viewModel is not null)
        {
            _ = _viewModel.PrepareDictationAsync();
            _ = _viewModel.RefreshReadinessAsync();

            // When the replies are read aloud, the speech engine is loaded now too, so the first sentence is not late
            if (_viewModel.SpokenReplies is { } spoken)
            {
                _ = spoken.PrepareAsync();
            }
        }
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        // A panel that goes away while the button is held must not leave the microphone open
        EndHold();
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>
    ///     Puts the speaker button back into the state of the toggle when the view model announces it. The button flips its
    ///     own state when it is used, and the view model may refuse the change (replies cannot be read aloud yet) or turn
    ///     it into Stop (speech plays); the binding does not undo a change that the view model refused, so this does.
    /// </summary>
    /// <param name="sender">The spoken replies.</param>
    /// <param name="e">The name of the property that changed.</param>
    private void OnSpokenRepliesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SpokenRepliesViewModel.IsOn)
            && sender is SpokenRepliesViewModel spoken
            && SpeakRepliesButton.IsChecked != spoken.IsOn)
        {
            SpeakRepliesButton.SetCurrentValue(ToggleButton.IsCheckedProperty, spoken.IsOn);
        }
    }

    /// <summary>
    ///     Starts listening because the pointer was pressed on the talk button.
    /// </summary>
    /// <param name="sender">The button.</param>
    /// <param name="e">The pointer event.</param>
    private void OnTalkPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(HoldToTalkButton).Properties.IsLeftButtonPressed)
        {
            return;
        }

        // Capture the pointer so that the release is seen wherever the pointer is when it comes
        if (BeginHold())
        {
            e.Pointer.Capture(HoldToTalkButton);
        }
    }

    /// <summary>
    ///     Ends listening because the pointer was released.
    /// </summary>
    /// <param name="sender">The button.</param>
    /// <param name="e">The pointer event.</param>
    private void OnTalkPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        EndHold();
    }

    /// <summary>
    ///     Ends listening because the button lost the pointer, which is a release as far as the user is concerned.
    /// </summary>
    /// <param name="sender">The button.</param>
    /// <param name="e">The event data.</param>
    private void OnTalkPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        EndHold();
    }

    /// <summary>
    ///     Starts listening because the space or the enter key was pressed on the focused talk button, so that the
    ///     keyboard can hold to talk as well.
    /// </summary>
    /// <param name="sender">The button.</param>
    /// <param name="e">The key event.</param>
    private void OnTalkKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Space or Key.Enter)
        {
            BeginHold();
        }
    }

    /// <summary>
    ///     Ends listening because the space or the enter key was released.
    /// </summary>
    /// <param name="sender">The button.</param>
    /// <param name="e">The key event.</param>
    private void OnTalkKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Space or Key.Enter)
        {
            EndHold();
        }
    }

    /// <summary>
    ///     Ends listening because the button lost the keyboard focus.
    /// </summary>
    /// <param name="sender">The button.</param>
    /// <param name="e">The event data.</param>
    private void OnTalkLostFocus(object? sender, RoutedEventArgs e)
    {
        EndHold();
    }

    /// <summary>
    ///     Starts a hold when the button is not held already and a message can be written.
    /// </summary>
    /// <returns><see langword="true" /> when a hold was started.</returns>
    private bool BeginHold()
    {
        if (_holding || _viewModel is not { CanTalk: true } viewModel)
        {
            return false;
        }

        _holding = true;
        _ = viewModel.BeginPushToTalkAsync();
        return true;
    }

    /// <summary>
    ///     Ends the hold, if there is one.
    /// </summary>
    private void EndHold()
    {
        if (!_holding)
        {
            return;
        }

        _holding = false;
        if (_viewModel is not null)
        {
            _ = _viewModel.EndPushToTalkAsync();
        }
    }

    /// <summary>
    ///     Puts the keyboard focus in the message when dictation has finished and added its words, so that the user can
    ///     press Enter to send them or keep editing. A dictation that was cancelled or given up does not move the focus.
    /// </summary>
    /// <param name="sender">The composer.</param>
    /// <param name="e">The event data.</param>
    private void OnComposerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ComposerViewModel.DictationState) || _composer is null)
        {
            return;
        }

        var previous = _lastDictationState;
        _lastDictationState = _composer.DictationState;
        if (previous == DictationState.Finishing && _lastDictationState == DictationState.Idle)
        {
            // The words are added just after the state changes, so the focus moves after that
            var transitioned = _composer;
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (ReferenceEquals(_composer, transitioned) && transitioned is { HasContent: true })
                {
                    ComposerView.FocusEditor();
                }
            });
        }
    }

    /// <summary>
    ///     Writes the prompt of the button in the message and puts the keyboard focus there, so that the user can change it
    ///     and send it.
    /// </summary>
    /// <param name="sender">The button of the prompt.</param>
    /// <param name="e">The event data.</param>
    private void OnPromptClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Content: string prompt } && _viewModel?.UsePrompt(prompt) == true)
        {
            ComposerView.FocusEditor();
        }
    }

    /// <summary>
    ///     Follows the latest row again when another conversation is shown (the transcript was emptied) or when the user
    ///     sent a message, which the user wants to see together with its answer.
    /// </summary>
    /// <param name="sender">The transcript.</param>
    /// <param name="e">What changed.</param>
    private void OnTranscriptChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        var userSent = e.Action == NotifyCollectionChangedAction.Add
                       && e.NewItems?.OfType<TranscriptEntryViewModel>().Any() == true;
        if (e.Action == NotifyCollectionChangedAction.Reset || userSent)
        {
            _followLatest = true;
        }
    }

    /// <summary>
    ///     Keeps the latest row in view while following, and tells from the movements of the reader whether to follow.
    /// </summary>
    /// <remarks>
    ///     A change of the content or of the height of the list (a row added or restored, a reply that grows, the first
    ///     layout, the composer that grows or shrinks, the window that is resized) scrolls to the end while following. A
    ///     movement of the offset is the reader's when nothing else changed, or when it went up while the content did not
    ///     shrink and the view did not grow, which are the only reasons for the layout to move the offset up; after a
    ///     movement of the reader, following goes on only when it left the reader at the end. A change that the layout
    ///     made is not the reader's, so it never stops the following; it starts it again when it leaves the reader at the
    ///     end, as when a reader who scrolled up a little makes the panel taller.
    /// </remarks>
    /// <param name="sender">The scroll viewer of the transcript.</param>
    /// <param name="e">How the content, the offset, and the height changed.</param>
    private void OnTranscriptScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        var contentChanged = e.ExtentDelta.Y != 0 || e.ViewportDelta.Y != 0;
        var layoutMovesUp = e.ExtentDelta.Y < 0 || e.ViewportDelta.Y > 0;
        var readerMoved = e.OffsetDelta.Y != 0 && (!contentChanged || (e.OffsetDelta.Y < 0 && !layoutMovesUp));
        if (readerMoved)
        {
            _followLatest = IsAtEnd();
        }
        else if (contentChanged)
        {
            _followLatest |= IsAtEnd();
        }

        if (contentChanged && _followLatest)
        {
            TranscriptScroll.ScrollToEnd();
        }
    }

    /// <summary>
    ///     Tells whether the reader is at the end of the transcript, within <see cref="FollowTolerance" />.
    /// </summary>
    /// <returns><see langword="true" /> when the bottom of the view is at most the tolerance above the end.</returns>
    private bool IsAtEnd() =>
        TranscriptScroll.Offset.Y + TranscriptScroll.Viewport.Height >= TranscriptScroll.Extent.Height - FollowTolerance;
}
