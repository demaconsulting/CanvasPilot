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

using DemaConsulting.CanvasPilot.LoggingSubsystem;
using DemaConsulting.CanvasPilot.SettingsSubsystem;
using DemaConsulting.CanvasPilot.SpeechSubsystem;
using DemaConsulting.Speech.AudioSubsystem;
using DemaConsulting.Speech.ModelManagementSubsystem;
using DemaConsulting.Speech.SynthesisSubsystem;
using NSubstitute;

namespace DemaConsulting.CanvasPilot.Tests;

/// <summary>
///     Unit tests for <see cref="ReplySpeaker" />. The model service and the audio service are substitutes, and the
///     engine, the sessions, and the devices are fakes that play no audio, so no model, speakers, or native speech
///     runtime is needed; the check for the native files is also a substitute.
/// </summary>
public sealed class ReplySpeakerTests : IDisposable
{
    /// <summary>
    ///     Temporary folder for the log, created fresh for each test and removed on disposal.
    /// </summary>
    private readonly string _tempRoot = Directory.CreateTempSubdirectory("canvaspilot-tests-").FullName;

    /// <inheritdoc />
    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    /// <summary>
    ///     Test that a speaker without a chosen text-to-speech model says so, names the Speech page, and loads nothing.
    /// </summary>
    [Fact]
    public void ReplySpeaker_CheckAvailability_NoModelChosen_ExplainsAndLoadsNothing()
    {
        // Arrange: settings without a text-to-speech model
        var harness = new ReplySpeakerHarness();
        harness.Settings.Current = new AppSettings();
        using var speaker = harness.CreateSpeaker();

        // Act: check
        var availability = speaker.CheckAvailability();

        // Assert: the reason and the next step are given, and no engine was loaded
        Assert.Equal(SpokenReplyAvailabilityReason.NoModelChosen, availability.Reason);
        Assert.Contains("text-to-speech model", availability.Message, StringComparison.Ordinal);
        Assert.Contains("Speech page", availability.Message, StringComparison.Ordinal);
        Assert.Equal(0, harness.Loads);
    }

    /// <summary>
    ///     Test that a chosen model that is not downloaded, or is not a text-to-speech model, is explained by name.
    /// </summary>
    [Fact]
    public void ReplySpeaker_CheckAvailability_ModelNotDownloaded_Explains()
    {
        // Arrange: the model is listed but not downloaded, and in a second case is a speech-to-text model
        var notDownloaded = new ReplySpeakerHarness();
        notDownloaded.ListInstalled(SpeechModelState.NotDownloaded);
        var wrongRole = new ReplySpeakerHarness();
        wrongRole.ListInstalled(role: SpeechModelRole.Recognition);
        using var first = notDownloaded.CreateSpeaker();
        using var second = wrongRole.CreateSpeaker();

        // Act: check both
        var results = new[] { first.CheckAvailability(), second.CheckAvailability() };

        // Assert: both say the model is not downloaded, by name, with the next step, and nothing was loaded
        Assert.All(results, result =>
        {
            Assert.Equal(SpokenReplyAvailabilityReason.ModelNotInstalled, result.Reason);
            Assert.Contains("Model tts-one", result.Message, StringComparison.Ordinal);
            Assert.Contains("Download it on the Speech page", result.Message, StringComparison.Ordinal);
        });
        Assert.Equal(0, notDownloaded.Loads + wrongRole.Loads);
    }

    /// <summary>
    ///     Test that a stored text-to-speech model that the catalog does not list, as after an update replaced the
    ///     models, is reported once as replaced with a notice that leads to the Speech page, that the stale choice and
    ///     its parameter values are cleared while the other choices are kept, and that the next check says that no
    ///     model is chosen.
    /// </summary>
    [Fact]
    public void ReplySpeaker_CheckAvailability_ReplacedModel_NoticeOnceAndClearsChoice()
    {
        // Arrange: settings from an earlier version that name a voice this version does not list
        var harness = new ReplySpeakerHarness();
        harness.Settings.Current = new AppSettings
        {
            Speech = new SpeechSettings
            {
                TtsModelId = "kokoro-int8-en-v0_19",
                SttModelId = "stt-kept",
                PlaybackDevice = "Speakers A",
                SpeakReplies = true,
                ModelParameters = new Dictionary<string, IReadOnlyDictionary<string, string>>
                {
                    ["kokoro-int8-en-v0_19"] = new Dictionary<string, string> { ["speaker"] = "3" },
                    ["stt-kept"] = new Dictionary<string, string> { ["language"] = "en-US" },
                },
            },
        };
        using var speaker = harness.CreateSpeaker();

        // Act: check twice
        var first = speaker.CheckAvailability();
        var second = speaker.CheckAvailability();

        // Assert: the first check is the notice, the stale choice is cleared, the other choices are kept, the next
        // check says that no model is chosen, and no engine was loaded
        Assert.Equal(SpokenReplyAvailabilityReason.ModelReplaced, first.Reason);
        Assert.Contains("replaced", first.Message, StringComparison.Ordinal);
        Assert.Contains("Speech page", first.Message, StringComparison.Ordinal);
        var speech = harness.Settings.Current.Speech;
        Assert.Equal(string.Empty, speech.TtsModelId);
        Assert.Equal("stt-kept", speech.SttModelId);
        Assert.Equal("Speakers A", speech.PlaybackDevice);
        Assert.True(speech.SpeakReplies);
        Assert.Equal(["stt-kept"], speech.ModelParameters.Keys);
        Assert.Equal(SpokenReplyAvailabilityReason.NoModelChosen, second.Reason);
        Assert.Equal(0, harness.Loads);
    }

    /// <summary>
    ///     Test that preparing, whose answer nobody shows, reports a replaced text-to-speech model but keeps the stale
    ///     choice, so that the first reply that is spoken still reports the one-time notice and clears it, and the next
    ///     reply says that no model is chosen.
    /// </summary>
    [Fact]
    public async Task ReplySpeaker_PrepareAsync_ReplacedModel_KeepsChoiceUntilTheNoticeIsShown()
    {
        // Arrange: settings from an earlier version that read replies aloud with a voice this version does not list
        var harness = new ReplySpeakerHarness();
        harness.Settings.Current = new AppSettings
        {
            Speech = new SpeechSettings { TtsModelId = "kokoro-int8-en-v0_19", PlaybackDevice = "Speakers A", SpeakReplies = true },
        };
        using var speaker = harness.CreateSpeaker();
        var failures = new System.Collections.Concurrent.ConcurrentQueue<SpokenReplyAvailability>();
        speaker.SpeakingFailed += (_, e) => failures.Enqueue(e);

        // Act: prepare, as the chat panel does when it is shown, then speak two replies
        var prepared = await speaker.PrepareAsync(TestContext.Current.CancellationToken);
        var afterPrepare = harness.Settings.Current.Speech.TtsModelId;
        speaker.Speak("First reply.");
        await ReplySpeakerHarness.WaitUntilAsync(() => failures.Count == 1 && !speaker.IsSpeaking, "the first failure");
        speaker.Speak("Second reply.");
        await ReplySpeakerHarness.WaitUntilAsync(() => failures.Count == 2 && !speaker.IsSpeaking, "the second failure");

        // Assert: preparing reported the replacement and kept the voice, the first reply gave the notice and cleared the
        // voice, the second says that no model is chosen, the choice to read replies aloud is kept, and nothing was loaded
        Assert.Equal(SpokenReplyAvailabilityReason.ModelReplaced, prepared.Reason);
        Assert.Equal("kokoro-int8-en-v0_19", afterPrepare);
        Assert.Equal(
            [SpokenReplyAvailabilityReason.ModelReplaced, SpokenReplyAvailabilityReason.NoModelChosen],
            failures.Select(failure => failure.Reason));
        Assert.Equal(string.Empty, harness.Settings.Current.Speech.TtsModelId);
        Assert.True(harness.Settings.Current.Speech.SpeakReplies);
        Assert.Equal(0, harness.Loads);
    }

    /// <summary>
    ///     Test that missing native speech files are reported by name before anything is loaded.
    /// </summary>
    [Fact]
    public void ReplySpeaker_CheckAvailability_RuntimeFilesMissing_ExplainsWithoutLoading()
    {
        // Arrange: the native files are missing
        var harness = new ReplySpeakerHarness { MissingRuntimeFiles = ["onnxruntime.dll"] };
        using var speaker = harness.CreateSpeaker();

        // Act: check
        var availability = speaker.CheckAvailability();

        // Assert: the runtime is named as missing and nothing was loaded
        Assert.Equal(SpokenReplyAvailabilityReason.SpeechRuntimeMissing, availability.Reason);
        Assert.Contains("onnxruntime.dll", availability.Message, StringComparison.Ordinal);
        Assert.Equal(0, harness.Loads);
    }

    /// <summary>
    ///     Test that a machine without speakers, or whose audio system cannot be used, is explained with the next step.
    /// </summary>
    [Fact]
    public void ReplySpeaker_CheckAvailability_NoPlaybackDevice_Explains()
    {
        // Arrange: one machine without speakers and one whose audio system fails
        var noSpeakers = new ReplySpeakerHarness();
        noSpeakers.Audio.Enumerate().Returns(new AudioDeviceSnapshot([], []));
        var noAudio = new ReplySpeakerHarness();
        noAudio.Audio.Enumerate().Returns(AudioDeviceSnapshot.Unavailable("The audio system could not be used."));
        using var first = noSpeakers.CreateSpeaker();
        using var second = noAudio.CreateSpeaker();

        // Act: check both
        var results = new[] { first.CheckAvailability(), second.CheckAvailability() };

        // Assert: both are about the speakers and say what to do
        Assert.All(results, result =>
        {
            Assert.Equal(SpokenReplyAvailabilityReason.NoPlaybackDevice, result.Reason);
            Assert.Contains("Connect speakers or headphones", result.Message, StringComparison.Ordinal);
        });
        Assert.Contains("audio system", results[1].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a speaker with a downloaded model, the native files, and speakers is ready, without loading an engine.
    /// </summary>
    [Fact]
    public void ReplySpeaker_CheckAvailability_EverythingSetUp_IsReady()
    {
        // Arrange: everything is there
        var harness = new ReplySpeakerHarness();
        using var speaker = harness.CreateSpeaker();

        // Act: check
        var availability = speaker.CheckAvailability();

        // Assert: ready, with no message, and nothing was loaded just to find out
        Assert.True(availability.IsAvailable);
        Assert.Equal(string.Empty, availability.Message);
        Assert.Equal(0, harness.Loads);
    }

    /// <summary>
    ///     Test that two texts given one after the other are spoken in that order through the chosen speakers.
    /// </summary>
    [Fact]
    public async Task ReplySpeaker_Speak_TwoTexts_AreSpokenInOrder()
    {
        // Arrange: a speaker whose first text plays until it is released
        var harness = new ReplySpeakerHarness { ConfigureEngine = engine => engine.ConfigureSession = (session, _) => session.Hold() };
        using var speaker = harness.CreateSpeaker();

        // Act: give the first text, wait until it plays, give the second, and let both play
        speaker.Speak("First sentence.");
        await ReplySpeakerHarness.WaitUntilAsync(() => harness.AllSessions() is [{ IsPlaying: true }], "the first text to play");
        var session = harness.AllSessions()[0];
        speaker.Speak("Second sentence.");
        session.Release();
        await ReplySpeakerHarness.WaitUntilAsync(() => !speaker.IsSpeaking, "the speech to end");

        // Assert: the texts were spoken in order through the one session over the chosen speakers
        Assert.Equal(["First sentence.", "Second sentence."], session.Texts);
        Assert.Equal("Speakers A", Assert.Single(harness.Devices).Name);
    }

    /// <summary>
    ///     Test that the texts given while one is playing are joined and spoken together next, because the library plays
    ///     one text at a time.
    /// </summary>
    [Fact]
    public async Task ReplySpeaker_Speak_TextsQueuedWhileSpeaking_AreSpokenTogetherNext()
    {
        // Arrange: a speaker whose first text plays until it is released
        var harness = new ReplySpeakerHarness { ConfigureEngine = engine => engine.ConfigureSession = (session, _) => session.Hold() };
        using var speaker = harness.CreateSpeaker();
        speaker.Speak("One.");
        await ReplySpeakerHarness.WaitUntilAsync(() => harness.AllSessions() is [{ IsPlaying: true }], "the first text to play");
        var session = harness.AllSessions()[0];

        // Act: queue two more while it plays, then release it
        speaker.Speak("Two.");
        speaker.Speak("Three.");
        session.Release();
        await ReplySpeakerHarness.WaitUntilAsync(() => !speaker.IsSpeaking, "the speech to end");

        // Assert: the queued texts were spoken as one text
        Assert.Equal(["One.", "Two. Three."], session.Texts);
    }

    /// <summary>
    ///     Test that giving a text returns before the text has been spoken, so that the caller is never blocked by audio.
    /// </summary>
    [Fact]
    public async Task ReplySpeaker_Speak_ReturnsBeforeSpeechEnds()
    {
        // Arrange: a speaker whose texts play until they are released
        var harness = new ReplySpeakerHarness { ConfigureEngine = engine => engine.ConfigureSession = (session, _) => session.Hold() };
        using var speaker = harness.CreateSpeaker();

        // Act: give a text
        speaker.Speak("A long sentence that takes a while.");

        // Assert: the call returned while the speech is still going, and the speech plays on a worker
        Assert.True(speaker.IsSpeaking);
        await ReplySpeakerHarness.WaitUntilAsync(() => harness.AllSessions() is [{ IsPlaying: true }], "the text to play");
        Assert.True(speaker.IsSpeaking);
        harness.AllSessions()[0].Release();
        await ReplySpeakerHarness.WaitUntilAsync(() => !speaker.IsSpeaking, "the speech to end");
    }

    /// <summary>
    ///     Test that the engine and the session are loaded once and reused for the next reply.
    /// </summary>
    [Fact]
    public async Task ReplySpeaker_Speak_SecondReply_ReusesTheLoadedEngine()
    {
        // Arrange: a speaker that has spoken one reply
        var harness = new ReplySpeakerHarness();
        using var speaker = harness.CreateSpeaker();
        speaker.Speak("First reply.");
        await ReplySpeakerHarness.WaitUntilAsync(() => harness.AllSessions() is [{ Texts.Count: 1 }] && !speaker.IsSpeaking, "the first reply");

        // Act: speak a second reply
        speaker.Speak("Second reply.");
        await ReplySpeakerHarness.WaitUntilAsync(() => harness.AllSessions() is [{ Texts.Count: 2 }] && !speaker.IsSpeaking, "the second reply");

        // Assert: one load, one device, and one session
        Assert.Equal(1, harness.Loads);
        Assert.Single(harness.Devices);
        Assert.Single(harness.AllSessions());
    }

    /// <summary>
    ///     Test that a changed speaker setting loads the engine again and a changed playback device binds a new session,
    ///     each releasing what it replaces.
    /// </summary>
    [Fact]
    public async Task ReplySpeaker_Speak_ChangedModelSpeakerOrDevice_LoadsOrBindsAgain()
    {
        // Arrange: a speaker that has spoken one reply
        var harness = new ReplySpeakerHarness();
        using var speaker = harness.CreateSpeaker();
        speaker.Speak("One.");
        await ReplySpeakerHarness.WaitUntilAsync(() => harness.AllSessions().Count == 1 && !speaker.IsSpeaking, "the first reply");

        // Act: choose other speakers and speak, then choose another voice and speak
        harness.Settings.Current = harness.Settings.Current with { Speech = harness.Settings.Current.Speech with { PlaybackDevice = "Speakers B" } };
        speaker.Speak("Two.");
        await ReplySpeakerHarness.WaitUntilAsync(() => harness.AllSessions().Count == 2 && !speaker.IsSpeaking, "the second reply");
        harness.Settings.Current = harness.Settings.Current with
        {
            Speech = harness.Settings.Current.Speech with
            {
                ModelParameters = new Dictionary<string, IReadOnlyDictionary<string, string>> { ["tts-one"] = new Dictionary<string, string> { ["speaker"] = "1" } },
            },
        };
        speaker.Speak("Three.");
        await ReplySpeakerHarness.WaitUntilAsync(() => harness.AllSessions().Count == 3 && !speaker.IsSpeaking, "the third reply");

        // Assert: the device change kept the engine and released the old session and device; the voice change loaded a
        // new engine and released the old one
        Assert.Equal(2, harness.Loads);
        Assert.Equal(["Speakers A", "Speakers B", "Speakers B"], harness.Devices.Select(device => device.Name));
        var sessions = harness.AllSessions();
        Assert.Equal(1, sessions[0].Disposals);
        Assert.Equal(1, sessions[1].Disposals);
        Assert.True(harness.Devices[0].Disposed);
        Assert.True(harness.Engines[0].Disposed);
        Assert.False(harness.Engines[1].Disposed);
    }

    /// <summary>
    ///     Test that the engine is loaded for the chosen model with its stored settings, which include the chosen speaker,
    ///     and that the session plays through the chosen device.
    /// </summary>
    [Fact]
    public async Task ReplySpeaker_Speak_UsesTheChosenSpeakerParametersAndPlaybackDevice()
    {
        // Arrange: a chosen speaker setting and a chosen device
        var harness = new ReplySpeakerHarness();
        harness.Settings.Current = new AppSettings
        {
            Speech = new SpeechSettings
            {
                TtsModelId = "tts-one",
                PlaybackDevice = "Headphones",
                ModelParameters = new Dictionary<string, IReadOnlyDictionary<string, string>> { ["tts-one"] = new Dictionary<string, string> { ["speaker"] = "1" } },
            },
        };
        using var speaker = harness.CreateSpeaker();

        // Act: speak
        speaker.Speak("Hello.");
        await ReplySpeakerHarness.WaitUntilAsync(() => harness.AllSessions().Count == 1 && !speaker.IsSpeaking, "the reply");

        // Assert: the model, its stored speaker, and the device were the chosen ones
        Assert.Equal("tts-one", harness.LastModelId);
        Assert.Equal("1", harness.LastParameters!["speaker"]);
        var device = Assert.Single(harness.Devices);
        Assert.Equal("Headphones", device.Name);
        Assert.Same(device, harness.AllSessions()[0].Device);
    }

    /// <summary>
    ///     Test that stopping while a text plays stops the session, drops the queue, and reports at once that nothing is
    ///     spoken, and that a text given afterwards is spoken.
    /// </summary>
    [Fact]
    public async Task ReplySpeaker_Stop_WhileSpeaking_StopsTheSessionDropsTheQueueAndReportsNotSpeaking()
    {
        // Arrange: a text plays and another waits
        var harness = new ReplySpeakerHarness { ConfigureEngine = engine => engine.ConfigureSession = (session, _) => session.Hold() };
        using var speaker = harness.CreateSpeaker();
        speaker.Speak("Playing.");
        await ReplySpeakerHarness.WaitUntilAsync(() => harness.AllSessions() is [{ IsPlaying: true }], "the text to play");
        speaker.Speak("Waiting.");
        var session = harness.AllSessions()[0];

        // Act: stop
        speaker.Stop();
        var speakingRightAfter = speaker.IsSpeaking;
        await ReplySpeakerHarness.WaitUntilAsync(() => !session.IsPlaying && session.Stops > 0, "the session to stop");

        // Assert: not speaking at once, the session was stopped, and the waiting text was never spoken
        Assert.False(speakingRightAfter);
        Assert.Equal(["Playing."], session.Texts);

        // Act / Assert: a later text is spoken as usual
        session.Release();
        speaker.Speak("Later.");
        await ReplySpeakerHarness.WaitUntilAsync(() => session.Texts.Contains("Later.") && !speaker.IsSpeaking, "the later text");
    }

    /// <summary>
    ///     Test that the speaking state is on from the first text until the last one has been played, and that each change
    ///     is announced.
    /// </summary>
    [Fact]
    public async Task ReplySpeaker_IsSpeaking_FromFirstTextToTheEnd_RaisesSpeakingChanged()
    {
        // Arrange: a speaker that records its speaking state at each announcement
        var harness = new ReplySpeakerHarness { ConfigureEngine = engine => engine.ConfigureSession = (session, _) => session.Hold() };
        using var speaker = harness.CreateSpeaker();
        var states = new System.Collections.Concurrent.ConcurrentQueue<bool>();
        speaker.SpeakingChanged += (_, _) => states.Enqueue(speaker.IsSpeaking);

        // Act: speak a text and let it end
        speaker.Speak("Hello.");
        await ReplySpeakerHarness.WaitUntilAsync(() => harness.AllSessions() is [{ IsPlaying: true }], "the text to play");
        var whilePlaying = speaker.IsSpeaking;
        harness.AllSessions()[0].Release();
        await ReplySpeakerHarness.WaitUntilAsync(() => states.Count == 2, "the end to be announced");

        // Assert: speaking while it played, and two announcements: on, then off
        Assert.True(whilePlaying);
        Assert.Equal([true, false], states);
        Assert.False(speaker.IsSpeaking);
    }

    /// <summary>
    ///     Test that a failure of the playback is reported with a message, drops the session that failed, and the next
    ///     text is spoken with a new one.
    /// </summary>
    [Fact]
    public async Task ReplySpeaker_Speak_PlaybackFails_ReportsTheFailureAndTheNextSpeakWorks()
    {
        // Arrange: the first session fails for good
        var harness = new ReplySpeakerHarness
        {
            ConfigureEngine = engine => engine.ConfigureSession = (session, created) =>
            {
                if (created == 0)
                {
                    session.Failures.Enqueue(new SynthesisSessionFaultedException("The backend failed."));
                }
            },
        };
        using var speaker = harness.CreateSpeaker();
        var failures = new System.Collections.Concurrent.ConcurrentQueue<SpokenReplyAvailability>();
        speaker.SpeakingFailed += (_, e) => failures.Enqueue(e);

        // Act: speak once, which fails, then again
        speaker.Speak("First.");
        await ReplySpeakerHarness.WaitUntilAsync(() => !failures.IsEmpty && !speaker.IsSpeaking, "the failure");
        speaker.Speak("Second.");
        await ReplySpeakerHarness.WaitUntilAsync(() => harness.AllSessions().Count == 2 && !speaker.IsSpeaking, "the second text");

        // Assert: one failure with a message, the faulted session was released, and the second text was spoken by a new one
        var failure = Assert.Single(failures);
        Assert.Equal(SpokenReplyAvailabilityReason.EngineUnavailable, failure.Reason);
        Assert.False(string.IsNullOrWhiteSpace(failure.Message));
        var sessions = harness.AllSessions();
        Assert.Equal(1, sessions[0].Disposals);
        Assert.Equal(["Second."], sessions[1].Texts);
    }

    /// <summary>
    ///     Test that a playback device that cannot start because the hardware changed is replaced by a new one and the
    ///     text is spoken.
    /// </summary>
    [Fact]
    public async Task ReplySpeaker_Speak_StaleDevice_RetriesWithANewDevice()
    {
        // Arrange: the first session finds its device stale
        var harness = new ReplySpeakerHarness
        {
            ConfigureEngine = engine => engine.ConfigureSession = (session, created) =>
            {
                if (created == 0)
                {
                    session.Failures.Enqueue(new AudioDeviceUnavailableException("The device is gone."));
                }
            },
        };
        using var speaker = harness.CreateSpeaker();
        var failures = 0;
        speaker.SpeakingFailed += (_, _) => Interlocked.Increment(ref failures);

        // Act: speak
        speaker.Speak("Hello again.");
        await ReplySpeakerHarness.WaitUntilAsync(() => harness.AllSessions().Count == 2 && !speaker.IsSpeaking, "the retry");

        // Assert: a second device was made, the text was spoken through it, and no failure was reported
        Assert.Equal(2, harness.Devices.Count);
        Assert.True(harness.Devices[0].Disposed);
        Assert.Equal(["Hello again."], harness.AllSessions()[1].Texts);
        Assert.Equal(0, Volatile.Read(ref failures));
    }

    /// <summary>
    ///     Test that an engine that cannot be loaded is reported with the reason and the next step.
    /// </summary>
    [Fact]
    public async Task ReplySpeaker_Speak_EngineCannotLoad_ReportsWhy()
    {
        // Arrange: every load fails
        var harness = new ReplySpeakerHarness
        {
            LoadFailure = SynthesizerLoadResult.Failure(SynthesizerLoadStatus.EngineUnavailable, "The speech engine of 'Model tts-one' could not be started."),
        };
        using var speaker = harness.CreateSpeaker();
        SpokenReplyAvailability? failure = null;
        speaker.SpeakingFailed += (_, e) => failure = e;

        // Act: speak
        speaker.Speak("Hello.");
        await ReplySpeakerHarness.WaitUntilAsync(() => failure is not null && !speaker.IsSpeaking, "the failure");

        // Assert: the reason and the log hint are given, and nothing was played
        Assert.Equal(SpokenReplyAvailabilityReason.EngineUnavailable, failure!.Reason);
        Assert.Contains("could not be started", failure.Message, StringComparison.Ordinal);
        Assert.Contains("application log", failure.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Devices);
    }

    /// <summary>
    ///     Test that the choice of spoken replies is written to the settings.
    /// </summary>
    [Fact]
    public void ReplySpeaker_IsEnabled_Set_IsStoredInTheSettings()
    {
        // Arrange: a speaker over settings with spoken replies off
        var harness = new ReplySpeakerHarness();
        using var speaker = harness.CreateSpeaker();

        // Act: turn the choice on
        speaker.IsEnabled = true;

        // Assert: the settings hold it, and the other speech settings are kept
        Assert.True(harness.Settings.Current.Speech.SpeakReplies);
        Assert.Equal("tts-one", harness.Settings.Current.Speech.TtsModelId);
        Assert.True(speaker.IsEnabled);
    }

    /// <summary>
    ///     Test that the speaker reads the stored choice, and keeps a choice that could not be saved for the session.
    /// </summary>
    [Fact]
    public void ReplySpeaker_IsEnabled_ReadsTheStoredChoice()
    {
        // Arrange: stored settings with spoken replies on, and a second service whose file cannot be written
        var harness = new ReplySpeakerHarness();
        harness.Settings.Current = harness.Settings.Current with { Speech = harness.Settings.Current.Speech with { SpeakReplies = true } };
        using var speaker = harness.CreateSpeaker();
        var failing = Substitute.For<ISettingsService>();
        failing.Current.Returns(new AppSettings());
        failing.Update(Arg.Any<Func<AppSettings, AppSettings>>()).Returns(_ => throw new IOException("The disk is full."));
        using var unsaved = new ReplySpeaker(failing, harness.Models, harness.Audio, null, () => []);

        // Act: read the first, and turn the second on
        var stored = speaker.IsEnabled;
        unsaved.IsEnabled = true;

        // Assert: the stored choice was read, and the unsaved choice holds for the session
        Assert.True(stored);
        Assert.True(unsaved.IsEnabled);
    }

    /// <summary>
    ///     Test that disposing while a text plays stops it and releases the session, the device, and the engine.
    /// </summary>
    [Fact]
    public async Task ReplySpeaker_Dispose_WhileSpeaking_StopsAndReleasesSessionDeviceAndEngine()
    {
        // Arrange: a text plays
        var harness = new ReplySpeakerHarness { ConfigureEngine = engine => engine.ConfigureSession = (session, _) => session.Hold() };
        var speaker = harness.CreateSpeaker();
        speaker.Speak("Playing.");
        await ReplySpeakerHarness.WaitUntilAsync(() => harness.AllSessions() is [{ IsPlaying: true }], "the text to play");

        // Act: dispose, then try to speak again
        speaker.Dispose();
        speaker.Speak("After.");

        // Assert: everything was released, nothing more was spoken, and the speaker is quiet
        var session = harness.AllSessions()[0];
        Assert.False(session.IsPlaying);
        Assert.Equal(1, session.Disposals);
        Assert.True(Assert.Single(harness.Devices).Disposed);
        Assert.True(Assert.Single(harness.Engines).Disposed);
        Assert.Equal(["Playing."], session.Texts);
        Assert.False(speaker.IsSpeaking);
    }

    /// <summary>
    ///     Test that the text that is spoken never reaches the application log, even when speaking fails.
    /// </summary>
    [Fact]
    public async Task ReplySpeaker_Speak_NeverWritesTheTextToTheLog()
    {
        // Arrange: a log in the temporary folder and a session that fails the first text
        var logger = new RollingFileLogger(Path.Combine(_tempRoot, "logs"));
        var harness = new ReplySpeakerHarness
        {
            ConfigureEngine = engine => engine.ConfigureSession = (session, created) =>
            {
                if (created == 0)
                {
                    session.Failures.Enqueue(new InvalidOperationException("Playback broke."));
                }
            },
        };
        using var speaker = harness.CreateSpeaker(logger);
        var failed = false;
        speaker.SpeakingFailed += (_, _) => failed = true;

        // Act: speak a text that fails, then one that plays
        speaker.Speak("The secret plan is purple.");
        await ReplySpeakerHarness.WaitUntilAsync(() => failed && !speaker.IsSpeaking, "the failure");
        speaker.Speak("Another hidden sentence.");
        await ReplySpeakerHarness.WaitUntilAsync(() => harness.AllSessions() is [{ Texts.Count: 2 }] && !speaker.IsSpeaking, "the second text");

        // Assert: the log has entries about the speech, but none of the words that were spoken
        var log = await File.ReadAllTextAsync(logger.ActiveFilePath, TestContext.Current.CancellationToken);
        Assert.Contains("Playing a spoken reply failed", log, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", log, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hidden", log, StringComparison.OrdinalIgnoreCase);
    }
}
