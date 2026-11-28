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

using DemaConsulting.CanvasPilot.ChatSubsystem;
using DemaConsulting.CanvasPilot.SpeechSubsystem;

namespace DemaConsulting.CanvasPilot.Tests;

/// <summary>
///     Unit tests for <see cref="SpokenRepliesViewModel" />. The reply speaker is a fake that plays nothing; the
///     Markdown conversion is the real <see cref="SpokenReplyText" />, a documented dependency of the unit.
/// </summary>
public sealed class SpokenRepliesViewModelTests
{
    /// <summary>
    ///     Test that turning the toggle on when replies can be read aloud turns it on, stores the choice, and prepares the
    ///     speech engine.
    /// </summary>
    [Fact]
    public void SpokenRepliesViewModel_IsOn_SetWhenReady_TurnsOnAndRemembers()
    {
        // Arrange: a speaker that can read aloud
        var speaker = new FakeReplySpeaker();
        using var spoken = new SpokenRepliesViewModel(speaker);

        // Act: turn the toggle on
        spoken.IsOn = true;

        // Assert: on, remembered, nothing to set up, and the engine was prepared
        Assert.True(spoken.IsOn);
        Assert.True(speaker.IsEnabled);
        Assert.False(spoken.HasSetupMessage);
        Assert.Equal(1, speaker.Preparations);
    }

    /// <summary>
    ///     Test that turning the toggle on when replies cannot be read aloud leaves it off, says what to set up, and
    ///     announces the toggle so that a bound control returns to off.
    /// </summary>
    [Fact]
    public void SpokenRepliesViewModel_IsOn_SetWhenUnavailable_StaysOffAndExplains()
    {
        // Arrange: a speaker without a model
        var speaker = new FakeReplySpeaker
        {
            Availability = new SpokenReplyAvailability(SpokenReplyAvailabilityReason.NoModelChosen, "Choose a text-to-speech model."),
        };
        using var spoken = new SpokenRepliesViewModel(speaker);
        var announced = new List<string?>();
        spoken.PropertyChanged += (_, e) => announced.Add(e.PropertyName);

        // Act: try to turn the toggle on
        spoken.IsOn = true;

        // Assert: off, not remembered, the message is shown, and the toggle was announced
        Assert.False(spoken.IsOn);
        Assert.False(speaker.IsEnabled);
        Assert.True(spoken.HasSetupMessage);
        Assert.Equal("Choose a text-to-speech model.", spoken.SetupMessage);
        Assert.Contains(nameof(SpokenRepliesViewModel.IsOn), announced);
    }

    /// <summary>
    ///     Test that turning the toggle off while speech plays stops the speech and leaves the toggle on.
    /// </summary>
    [Fact]
    public void SpokenRepliesViewModel_IsOn_SetOffWhileSpeaking_StopsAndStaysOn()
    {
        // Arrange: a toggle that is on while speech plays
        var speaker = new FakeReplySpeaker { IsEnabled = true };
        using var spoken = new SpokenRepliesViewModel(speaker);
        speaker.SetSpeaking(true);

        // Act: use the button, which is Stop now
        spoken.IsOn = false;

        // Assert: speech stopped, the toggle is still on and remembered, and the button is a toggle again
        Assert.Equal(1, speaker.Stops);
        Assert.True(spoken.IsOn);
        Assert.True(speaker.IsEnabled);
        Assert.False(spoken.IsSpeaking);

        // Act / Assert: once quiet, the button turns spoken replies off
        spoken.IsOn = false;
        Assert.False(spoken.IsOn);
        Assert.False(speaker.IsEnabled);
    }

    /// <summary>
    ///     Test that the button of the notice asks for the Speech page and closes the notice, and that the close button
    ///     closes it too.
    /// </summary>
    [Fact]
    public void SpokenRepliesViewModel_OpenSpeechSettings_RaisesTheRequestAndClearsTheMessage()
    {
        // Arrange: a notice that is shown
        var speaker = new FakeReplySpeaker
        {
            Availability = new SpokenReplyAvailability(SpokenReplyAvailabilityReason.NoPlaybackDevice, "Connect speakers."),
        };
        using var spoken = new SpokenRepliesViewModel(speaker);
        var requests = 0;
        spoken.OpenSpeechSettingsRequested += (_, _) => requests++;
        spoken.IsOn = true;

        // Act: open the Speech settings from the notice
        spoken.OpenSpeechSettingsCommand.Execute(null);

        // Assert: one request, and the notice is closed
        Assert.Equal(1, requests);
        Assert.False(spoken.HasSetupMessage);

        // Act / Assert: the close button closes a notice without a request
        spoken.IsOn = true;
        spoken.DismissSetupCommand.Execute(null);
        Assert.False(spoken.HasSetupMessage);
        Assert.Equal(1, requests);
    }

    /// <summary>
    ///     Test that the finished sentences of a reply go to the speaker as the reply grows, without Markdown, and each
    ///     sentence once.
    /// </summary>
    [Fact]
    public void SpokenRepliesViewModel_UpdateReply_On_GivesFinishedSentencesToTheSpeaker()
    {
        // Arrange: spoken replies that are on, and a reply
        var speaker = new FakeReplySpeaker { IsEnabled = true };
        using var spoken = new SpokenRepliesViewModel(speaker);
        var reply = new object();

        // Act: the reply grows three times
        spoken.UpdateReply(reply, "I made the **title** lar");
        spoken.UpdateReply(reply, "I made the **title** larger. The box");
        spoken.UpdateReply(reply, "I made the **title** larger. The box is blue. Done");

        // Assert: the two finished sentences, in order, as words
        Assert.Equal(["I made the title larger.", "The box is blue."], speaker.Spoken);
    }

    /// <summary>
    ///     Test that nothing is spoken while the toggle is off.
    /// </summary>
    [Fact]
    public void SpokenRepliesViewModel_UpdateReply_Off_SpeaksNothing()
    {
        // Arrange: spoken replies that are off
        var speaker = new FakeReplySpeaker();
        using var spoken = new SpokenRepliesViewModel(speaker);
        var reply = new object();

        // Act: a reply streams and ends
        spoken.UpdateReply(reply, "One sentence. Two sentences.");
        spoken.EndReply(reply, completed: true);

        // Assert: nothing was spoken
        Assert.Empty(speaker.Spoken);
    }

    /// <summary>
    ///     Test that nothing new is spoken while the user holds the talk control, and that speaking resumes afterwards.
    /// </summary>
    [Fact]
    public void SpokenRepliesViewModel_UpdateReply_WhileListening_SpeaksNothing()
    {
        // Arrange: spoken replies that are on, while the user holds the talk control
        var speaker = new FakeReplySpeaker { IsEnabled = true };
        using var spoken = new SpokenRepliesViewModel(speaker) { IsListening = true };
        var reply = new object();

        // Act: a sentence finishes while listening, then another after the user let go
        spoken.UpdateReply(reply, "Heard by the microphone. ");
        spoken.IsListening = false;
        spoken.UpdateReply(reply, "Heard by the microphone. Spoken afterwards. ");

        // Assert: only the sentence after the release was spoken
        Assert.Equal(["Spoken afterwards."], speaker.Spoken);
    }

    /// <summary>
    ///     Test that a reply that ends normally speaks its last, unfinished sentence.
    /// </summary>
    [Fact]
    public void SpokenRepliesViewModel_EndReply_Completed_SpeaksTheRest()
    {
        // Arrange: a reply whose last sentence has no end yet
        var speaker = new FakeReplySpeaker { IsEnabled = true };
        using var spoken = new SpokenRepliesViewModel(speaker);
        var reply = new object();
        spoken.UpdateReply(reply, "All done");

        // Act: the reply completes
        spoken.EndReply(reply, completed: true);

        // Assert: the rest was spoken
        Assert.Equal(["All done."], speaker.Spoken);
    }

    /// <summary>
    ///     Test that a reply that was stopped or failed drops its unfinished sentence.
    /// </summary>
    [Fact]
    public void SpokenRepliesViewModel_EndReply_StoppedOrFailed_DropsTheUnfinishedSentence()
    {
        // Arrange: a reply with a finished and an unfinished sentence
        var speaker = new FakeReplySpeaker { IsEnabled = true };
        using var spoken = new SpokenRepliesViewModel(speaker);
        var reply = new object();
        spoken.UpdateReply(reply, "First one. Cut off in the mid");

        // Act: the reply ends without completing
        spoken.EndReply(reply, completed: false);

        // Assert: only the finished sentence was spoken
        Assert.Equal(["First one."], speaker.Spoken);
    }

    /// <summary>
    ///     Test that stopping the speech stops the speaker and keeps the rest of the turn quiet.
    /// </summary>
    [Fact]
    public void SpokenRepliesViewModel_StopSpeaking_StopsTheSpeakerAndSilencesTheRestOfTheTurn()
    {
        // Arrange: a reply that is being spoken
        var speaker = new FakeReplySpeaker { IsEnabled = true };
        using var spoken = new SpokenRepliesViewModel(speaker);
        var reply = new object();
        spoken.UpdateReply(reply, "First one. ");

        // Act: stop, then the reply goes on and ends
        spoken.StopSpeaking();
        spoken.UpdateReply(reply, "First one. Second one. ");
        spoken.EndReply(reply, completed: true);

        // Assert: the speaker was stopped and nothing more was spoken
        Assert.Equal(1, speaker.Stops);
        Assert.Equal(["First one."], speaker.Spoken);
    }

    /// <summary>
    ///     Test that a new turn stops the speech of the last one and speaks its own replies again.
    /// </summary>
    [Fact]
    public void SpokenRepliesViewModel_BeginTurn_StopsSpeechAndTheNextTurnIsSpoken()
    {
        // Arrange: a turn that was silenced
        var speaker = new FakeReplySpeaker { IsEnabled = true };
        using var spoken = new SpokenRepliesViewModel(speaker);
        spoken.StopSpeaking();

        // Act: a message is sent, and its reply streams
        spoken.BeginTurn();
        var reply = new object();
        spoken.UpdateReply(reply, "The new answer. ");

        // Assert: the speech was stopped twice (stop, then the new turn), and the new reply was spoken
        Assert.Equal(2, speaker.Stops);
        Assert.Equal(["The new answer."], speaker.Spoken);
    }

    /// <summary>
    ///     Test that a change of the speaking state reported from a worker thread is applied on the thread of the view
    ///     model.
    /// </summary>
    [Fact]
    public async Task SpokenRepliesViewModel_SpeakingChanged_FromAWorkerThread_UpdatesOnTheContext()
    {
        // Arrange: a view model made on a thread with a context that runs posted work when the test says
        var context = new QueueingSynchronizationContext();
        var speaker = new FakeReplySpeaker { IsEnabled = true };
        var previous = SynchronizationContext.Current;
        SpokenRepliesViewModel spoken;
        SynchronizationContext.SetSynchronizationContext(context);
        try
        {
            spoken = new SpokenRepliesViewModel(speaker);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        using (spoken)
        {
            // Act: speech starts on a worker thread
            await Task.Run(() => speaker.SetSpeaking(true), TestContext.Current.CancellationToken);
            var beforeRun = spoken.IsSpeaking;
            context.RunAll();

            // Assert: the change waited for the context, then applied
            Assert.False(beforeRun);
            Assert.True(spoken.IsSpeaking);
        }
    }

    /// <summary>
    ///     Test that the name, the tooltip, and the icon of the button follow the toggle and the speaking state.
    /// </summary>
    [Fact]
    public void SpokenRepliesViewModel_ButtonNameAndToolTip_FollowTheState()
    {
        // Arrange: spoken replies that are off
        var speaker = new FakeReplySpeaker();
        using var spoken = new SpokenRepliesViewModel(speaker);

        // Act / Assert: off
        Assert.Equal(SpokenRepliesViewModel.ToggleName, spoken.ButtonName);
        Assert.Equal(SpokenRepliesViewModel.OffToolTip, spoken.ToolTip);
        Assert.True(spoken.ShowSpeakerOffIcon);

        // Act / Assert: on
        spoken.IsOn = true;
        Assert.Equal(SpokenRepliesViewModel.ToggleName, spoken.ButtonName);
        Assert.Equal(SpokenRepliesViewModel.OnToolTip, spoken.ToolTip);
        Assert.True(spoken.ShowSpeakerOnIcon);

        // Act / Assert: speaking
        speaker.SetSpeaking(true);
        Assert.Equal(SpokenRepliesViewModel.StopName, spoken.ButtonName);
        Assert.Equal(SpokenRepliesViewModel.StopName, spoken.ToolTip);
        Assert.True(spoken.ShowStopIcon);
        Assert.False(spoken.ShowSpeakerOnIcon);
    }

    /// <summary>
    ///     Test that a failure of the speaker shows what to set up.
    /// </summary>
    [Fact]
    public void SpokenRepliesViewModel_SpeakingFailed_ShowsWhatToSetUp()
    {
        // Arrange: spoken replies that are on
        var speaker = new FakeReplySpeaker { IsEnabled = true };
        using var spoken = new SpokenRepliesViewModel(speaker);

        // Act: the speakers were unplugged
        speaker.Fail(new SpokenReplyAvailability(SpokenReplyAvailabilityReason.NoPlaybackDevice, "Connect speakers or headphones."));

        // Assert: the notice says so
        Assert.True(spoken.HasSetupMessage);
        Assert.Equal("Connect speakers or headphones.", spoken.SetupMessage);
    }
}
