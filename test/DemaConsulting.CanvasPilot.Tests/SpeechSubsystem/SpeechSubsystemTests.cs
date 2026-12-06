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

using DemaConsulting.CanvasPilot.SettingsSubsystem;
using DemaConsulting.CanvasPilot.SpeechSubsystem;
using DemaConsulting.Speech.AudioSubsystem;
using DemaConsulting.Speech.ModelManagementSubsystem;
using DemaConsulting.Speech.RecognitionSubsystem;
using NSubstitute;

namespace DemaConsulting.CanvasPilot.Tests;

/// <summary>
///     Subsystem tests for the Speech subsystem: the real <see cref="AudioDeviceService" /> and
///     <see cref="SpeechModelService" /> (over substitute audio operations and a library catalog in a temporary
///     store with substitute models), the Speech settings page, the settings dialog, and the settings file working
///     together. Nothing is downloaded and no audio hardware is needed.
/// </summary>
public sealed class SpeechSubsystemTests : IDisposable
{
    /// <summary>
    ///     Temporary folder for the settings file and the model store, created fresh for each test and removed on
    ///     disposal.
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
    ///     Test that devices, models, and model parameters chosen in the dialog are stored by OK and shown again
    ///     by a dialog of the next run.
    /// </summary>
    [Fact]
    public void SpeechSubsystem_ConfigureSpeech_DialogOk_StoresDevicesModelsAndParameters()
    {
        // Arrange: the real services over a machine with devices and a catalog, and a dialog over the Speech page
        var settingsFolder = Path.Combine(_tempRoot, "settings");
        var service = new SettingsService(settingsFolder);
        using var models = CreateModelService();
        var page = new SpeechSettingsPageViewModel(CreateAudioService(["Mic A", "Mic B"], ["Out 1"]), models, SpeechTestData.Inline);
        var dialog = new SettingsDialogViewModel(service, [page]);

        // Act: the user chooses devices and models, edits a parameter, and chooses OK
        page.Devices.SelectedCaptureDevice = page.Devices.CaptureDevices.Single(device => device.Name == "Mic B");
        page.Devices.SelectedPlaybackDevice = page.Devices.PlaybackDevices.Single(device => device.Name == "Out 1");
        page.Models.SelectedSttModel = page.Models.SttModels.Single();
        page.Models.SelectedTtsModel = page.Models.TtsModels.Single();
        ((ChoiceParameterViewModel)page.TtsParameters.Parameters[0]).SelectedOption = ((ChoiceParameterViewModel)page.TtsParameters.Parameters[0]).Options[2];
        dialog.OkCommand.Execute(null);
        var restored = new SettingsService(settingsFolder).Load().Speech;

        // Assert: the next run has the choices, and a new page shows them
        Assert.Equal("Mic B", restored.CaptureDevice);
        Assert.Equal("Out 1", restored.PlaybackDevice);
        Assert.Equal("stt-one", restored.SttModelId);
        Assert.Equal("tts-one", restored.TtsModelId);
        Assert.Equal("c", restored.ModelParameters["tts-one"]["voice"]);
        var nextPage = new SpeechSettingsPageViewModel(CreateAudioService(["Mic A", "Mic B"], ["Out 1"]), models, SpeechTestData.Inline);
        nextPage.Load(new SettingsService(settingsFolder).Load());
        Assert.Equal("Mic B", nextPage.Devices.CaptureDeviceName);
        Assert.Equal("c", nextPage.TtsParameters.Parameters[0].ValueText);
    }

    /// <summary>
    ///     Test that the devices, the model rows, and the options of a choice parameter of the Speech page read as the
    ///     words they show, so a screen reader announces the chosen entry by those words and not by the record or the
    ///     type of the row.
    /// </summary>
    [Fact]
    public void SpeechSubsystem_AnnounceChosenEntries_SpeechPageLists_ReadAsTheirShownWords()
    {
        // Arrange: the real services over a machine with devices and a catalog, and a dialog over the Speech page
        var service = new SettingsService(Path.Combine(_tempRoot, "settings"));
        using var models = CreateModelService();
        var page = new SpeechSettingsPageViewModel(CreateAudioService(["Mic A"], ["Out 1"]), models, SpeechTestData.Inline);
        _ = new SettingsDialogViewModel(service, [page]);
        page.Models.SelectedTtsModel = page.Models.TtsModels.Single();
        var voice = (ChoiceParameterViewModel)page.TtsParameters.Parameters[0];

        // Act: read the text of every device, model row, and option
        var devices = page.Devices.CaptureDevices.Concat(page.Devices.PlaybackDevices).Select(device => (device.Label, Text: device.ToString())).ToList();
        var rows = page.Models.SttModels.Concat(page.Models.TtsModels).Select(row => (row.DisplayName, Text: row.ToString())).ToList();
        var options = voice.Options.Select(option => option.ToString()).ToList();

        // Assert: each text is the shown words
        Assert.All(devices, device => Assert.Equal(device.Label, device.Text));
        Assert.All(rows, row => Assert.Equal(row.DisplayName, row.Text));
        Assert.Equal(2, rows.Count);
        Assert.Equal(["Anna", "Ben", "Cleo"], options);
        Assert.Equal("Ben", voice.SelectedOption.ToString());
    }

    /// <summary>
    ///     Test that a machine with no audio system and an unusable model store does not stop the dialog, explains
    ///     what is missing, and keeps the stored choices when the user chooses OK.
    /// </summary>
    [Fact]
    public void SpeechSubsystem_ToleratePoorMachines_NoAudioNoModelStore_DialogStillWorks()
    {
        // Arrange: stored speech choices, an audio backend that fails, and a model store that cannot be created
        var settingsFolder = Path.Combine(_tempRoot, "settings");
        var service = new SettingsService(settingsFolder);
        service.Save(new AppSettings
        {
            Speech = new SpeechSettings { CaptureDevice = "USB mic", SttModelId = "stt-one" },
        });
        var audio = new AudioDeviceService(
            () => throw new DllNotFoundException("audio library is missing"),
            () => throw new DllNotFoundException("audio library is missing"),
            () => throw new DllNotFoundException("audio library is missing"));
        using var models = new SpeechModelService(() => throw new IOException("No model store."));
        var page = new SpeechSettingsPageViewModel(audio, models, SpeechTestData.Inline);
        var dialog = new SettingsDialogViewModel(service, [page]);
        var captureStatus = page.Devices.CaptureStatus;
        var modelsMessage = page.Models.Message;

        // Act: choose OK
        dialog.OkCommand.Execute(null);
        var restored = new SettingsService(settingsFolder).Load().Speech;

        // Assert: both problems were explained, nothing threw, and the stored choices survived
        Assert.Contains("audio library is missing", captureStatus, StringComparison.Ordinal);
        Assert.Contains("No model store.", modelsMessage, StringComparison.Ordinal);
        Assert.Equal(string.Empty, dialog.ErrorMessage);
        Assert.Equal("USB mic", restored.CaptureDevice);
        Assert.Equal("stt-one", restored.SttModelId);
    }

    /// <summary>
    ///     Test that closing the dialog, however it closes, cancels a model download that is still running.
    /// </summary>
    [Fact]
    public async Task SpeechSubsystem_CancelDownloadsOnClose_DialogCancelled_StopsRunningDownload()
    {
        // Arrange: a dialog over the Speech page with a download that runs until it is cancelled
        var models = SpeechTestData.Models(SpeechTestData.Descriptor("stt-one", SpeechModelRole.Recognition));
        CancellationToken received = default;
        models.DownloadAsync("stt-one", Arg.Any<IProgress<SpeechModelDownloadProgress>?>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                received = call.ArgAt<CancellationToken>(2);
                try
                {
                    await Task.Delay(Timeout.Infinite, received);
                }
                catch (OperationCanceledException)
                {
                    // Cancellation is the expected way for this download to end.
                }

                return new SpeechModelDownloadReport(SpeechModelDownloadStatus.Canceled, "Download canceled.");
            });
        var page = new SpeechSettingsPageViewModel(SpeechTestData.AudioDevices([], []), models, SpeechTestData.Inline);
        var dialog = new SettingsDialogViewModel(new SettingsService(Path.Combine(_tempRoot, "settings")), [page]);
        var download = page.Models.DownloadAsync(page.Models.SttModels.Single());
        var runningBeforeClose = page.Models.IsDownloading;

        // Act: the user cancels the dialog while the download runs
        dialog.CancelCommand.Execute(null);
        await download;

        // Assert: the download was running, was cancelled, and the model is left not downloaded
        Assert.True(runningBeforeClose);
        Assert.True(received.IsCancellationRequested);
        Assert.Equal(SpeechModelState.NotDownloaded, page.Models.SttModels.Single().State);
    }

    /// <summary>
    ///     Test that holding to talk with the real model service, audio service, and speech library pipeline over a
    ///     managed fake engine and a recorded sound file streams text and, on release, returns the final text. No
    ///     native speech runtime, model download, or microphone is used.
    /// </summary>
    [Fact]
    public async Task SpeechSubsystem_Dictation_FakeEngine_ReturnsFinalTextAfterRelease()
    {
        // Arrange: a settings file that chooses the fake model, the model installed in a temporary store, and a
        // recorded sound file standing in for the microphone
        var settings = new SettingsService(Path.Combine(_tempRoot, "settings"));
        settings.Save(new AppSettings { Speech = new SpeechSettings { SttModelId = "stt-fake" } });
        var model = new FakeRecognitionModel(
            "stt-fake",
            () => new FakeRecognitionBackend(
                [new SpeechRecognitionResult("hello", IsFinal: false), new SpeechRecognitionResult("hello wor", IsFinal: false)],
                new SpeechRecognitionResult("Hello world.", IsFinal: true)));
        DictationTestFiles.InstallModel(Path.Combine(_tempRoot, "models"), "stt-fake");
        var wave = Path.Combine(_tempRoot, "speech.wav");
        DictationTestFiles.WriteSilentWave(wave, seconds: 1, sampleRate: 16000);
        using var models = new SpeechModelService(
            () => new SpeechModelCatalog(new SpeechModelStoreOptions { RootPathOverride = Path.Combine(_tempRoot, "models") }).AddModels(model));
        var audio = new AudioDeviceService(
            () => [SpeechTestData.Capture("Recorded")],
            () => [],
            () => { },
            captureCreator: _ => new WavFileAudioCaptureDevice(wave, 1600));
        using var dictation = new DictationService(settings, models, audio, logger: null, findMissingRuntimeFiles: () => [], releaseTail: TimeSpan.Zero);

        // Act: the user presses and holds, words appear, and the user lets go
        var availability = dictation.CheckAvailability();
        var start = await dictation.BeginAsync(TestContext.Current.CancellationToken);
        var text = await start.Session!.EndAsync(TestContext.Current.CancellationToken);

        // Assert: dictation was available, the real library pipeline produced the final sentence, and the next hold
        // can start because everything was released
        Assert.True(availability.IsAvailable);
        Assert.Equal("Hello world.", text);
        Assert.Equal(string.Empty, start.Session.Problem);
        var next = await dictation.BeginAsync(TestContext.Current.CancellationToken);
        Assert.True(next.IsListening);
        await next.Session!.EndAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Test that every state in which dictation cannot work is explained through the real services without
    ///     loading an engine, including the missing native speech runtime, whose engine would crash the process.
    /// </summary>
    [Fact]
    public async Task SpeechSubsystem_Dictation_UnavailableStates_AreExplainedWithoutLoadingAnEngine()
    {
        // Arrange: an installed model whose backend must never be built, and a settings service to change the choice
        var settings = new SettingsService(Path.Combine(_tempRoot, "settings"));
        var model = new FakeRecognitionModel("stt-fake", () => throw new InvalidOperationException("an engine was loaded"));
        var other = new FakeRecognitionModel("stt-absent", () => throw new InvalidOperationException("an engine was loaded"));
        DictationTestFiles.InstallModel(Path.Combine(_tempRoot, "models"), "stt-fake");
        using var models = new SpeechModelService(
            () => new SpeechModelCatalog(new SpeechModelStoreOptions { RootPathOverride = Path.Combine(_tempRoot, "models") }).AddModels(model, other));
        var audio = new AudioDeviceService(() => [SpeechTestData.Capture("Mic")], () => [], () => { });
        using var runtimePresent = new DictationService(settings, models, audio, logger: null, findMissingRuntimeFiles: () => []);
        using var runtimeMissing = new DictationService(settings, models, audio, logger: null, findMissingRuntimeFiles: () => ["onnxruntime.dll"]);

        // Act: ask in each state
        var noModel = runtimePresent.CheckAvailability();
        settings.Save(new AppSettings { Speech = new SpeechSettings { SttModelId = "stt-absent" } });
        var notInstalled = runtimePresent.CheckAvailability();
        settings.Save(new AppSettings { Speech = new SpeechSettings { SttModelId = "stt-fake" } });
        var noRuntime = runtimeMissing.CheckAvailability();
        var begun = await runtimeMissing.BeginAsync(TestContext.Current.CancellationToken);
        var prepared = await runtimeMissing.PrepareAsync(TestContext.Current.CancellationToken);

        // Assert: each state has its own reason, and the backend factory, which would have thrown, was never reached
        Assert.Equal(DictationAvailabilityReason.NoModelChosen, noModel.Reason);
        Assert.Equal(DictationAvailabilityReason.ModelNotInstalled, notInstalled.Reason);
        Assert.Equal(DictationAvailabilityReason.SpeechRuntimeMissing, noRuntime.Reason);
        Assert.Equal(DictationAvailabilityReason.SpeechRuntimeMissing, begun.Availability.Reason);
        Assert.Equal(DictationAvailabilityReason.SpeechRuntimeMissing, prepared.Reason);
    }

    /// <summary>
    ///     Test that spoken replies, with the real model service, audio service, reply speaker, and speech library pipeline
    ///     over a managed voice and a recording playback device, speak each text through the chosen device with the chosen
    ///     speaker, sentence by sentence. No native speech runtime, model download, or speakers are used.
    /// </summary>
    [Fact]
    public async Task SpeechSubsystem_SpeakReplies_ManagedModel_PlaysTextThroughTheChosenDevice()
    {
        // Arrange: settings that choose the managed voice, its second speaker, and named speakers; the voice installed in
        // a temporary store; and a recording device standing in for the speakers
        var settings = new SettingsService(Path.Combine(_tempRoot, "settings"));
        settings.Save(new AppSettings
        {
            Speech = new SpeechSettings
            {
                TtsModelId = "tts-fake",
                PlaybackDevice = "Desk speakers",
                ModelParameters = new Dictionary<string, IReadOnlyDictionary<string, string>>
                {
                    ["tts-fake"] = new Dictionary<string, string> { [FakeSynthesisModel.SpeakerParameter] = "1" },
                },
            },
        });
        var model = new FakeSynthesisModel("tts-fake");
        DictationTestFiles.InstallModel(Path.Combine(_tempRoot, "models"), "tts-fake");
        using var models = new SpeechModelService(
            () => new SpeechModelCatalog(new SpeechModelStoreOptions { RootPathOverride = Path.Combine(_tempRoot, "models") }).AddModels(model));
        var devices = new System.Collections.Concurrent.ConcurrentQueue<RecordingPlaybackDevice>();
        var audio = new AudioDeviceService(
            () => [],
            () => [SpeechTestData.Playback("Desk speakers")],
            () => { },
            playbackCreator: name =>
            {
                var device = new RecordingPlaybackDevice(name ?? string.Empty);
                devices.Enqueue(device);
                return device;
            });
        using var speaker = new ReplySpeaker(settings, models, audio, logger: null, findMissingRuntimeFiles: () => []);

        // Act: check, then speak two sentences and wait for them to be played
        var availability = speaker.CheckAvailability();
        speaker.Speak("The title is larger now. The box is blue.");
        await ReplySpeakerHarness.WaitUntilAsync(() => !speaker.IsSpeaking, "the speech to end");

        // Assert: speech was available, each sentence was synthesized with the chosen speaker, and the audio went to the
        // chosen device, which was started and stopped
        Assert.True(availability.IsAvailable);
        var generated = model.Backend.Generated.ToArray();
        Assert.Contains(generated, item => item.Text.Contains("title is larger", StringComparison.Ordinal));
        Assert.Contains(generated, item => item.Text.Contains("box is blue", StringComparison.Ordinal));
        Assert.True(generated.Length >= 2);
        Assert.All(generated, item => Assert.Equal(1, item.SpeakerId));
        var device = Assert.Single(devices);
        Assert.Equal("Desk speakers", device.Name);
        Assert.True(device.Starts >= 1);
        Assert.True(device.Stops >= 1);
        Assert.True(device.SamplesWritten > 0);
    }

    /// <summary>
    ///     Test that every state in which replies cannot be read aloud is explained through the real services, each with
    ///     its own reason, without loading an engine.
    /// </summary>
    [Fact]
    public void SpeechSubsystem_SpeakReplies_UnavailableStates_AreExplainedWithoutLoadingAnEngine()
    {
        // Arrange: an installed voice that counts its loads, an uninstalled voice, and audio services with and without
        // speakers
        var settings = new SettingsService(Path.Combine(_tempRoot, "settings"));
        var model = new FakeSynthesisModel("tts-fake");
        var absent = new FakeSynthesisModel("tts-absent");
        DictationTestFiles.InstallModel(Path.Combine(_tempRoot, "models"), "tts-fake");
        using var models = new SpeechModelService(
            () => new SpeechModelCatalog(new SpeechModelStoreOptions { RootPathOverride = Path.Combine(_tempRoot, "models") }).AddModels(model, absent));
        var withSpeakers = new AudioDeviceService(() => [], () => [SpeechTestData.Playback("Speakers")], () => { });
        var withoutSpeakers = new AudioDeviceService(() => [], () => [], () => { });
        using var present = new ReplySpeaker(settings, models, withSpeakers, logger: null, findMissingRuntimeFiles: () => []);
        using var missingRuntime = new ReplySpeaker(settings, models, withSpeakers, logger: null, findMissingRuntimeFiles: () => ["onnxruntime.dll"]);
        using var noSpeakers = new ReplySpeaker(settings, models, withoutSpeakers, logger: null, findMissingRuntimeFiles: () => []);

        // Act: ask in each state
        var noModel = present.CheckAvailability();
        settings.Save(new AppSettings { Speech = new SpeechSettings { TtsModelId = "tts-absent" } });
        var notInstalled = present.CheckAvailability();
        settings.Save(new AppSettings { Speech = new SpeechSettings { TtsModelId = "tts-fake" } });
        var noRuntime = missingRuntime.CheckAvailability();
        var noDevice = noSpeakers.CheckAvailability();

        // Assert: each state has its own reason and message, and no engine was loaded
        Assert.Equal(SpokenReplyAvailabilityReason.NoModelChosen, noModel.Reason);
        Assert.Equal(SpokenReplyAvailabilityReason.ModelNotInstalled, notInstalled.Reason);
        Assert.Equal(SpokenReplyAvailabilityReason.SpeechRuntimeMissing, noRuntime.Reason);
        Assert.Equal(SpokenReplyAvailabilityReason.NoPlaybackDevice, noDevice.Reason);
        Assert.Equal(4, new[] { noModel, notInstalled, noRuntime, noDevice }.Select(result => result.Message).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(0, model.BackendsCreated + absent.BackendsCreated);
    }

    /// <summary>
    ///     Test that a settings file from an earlier version, whose speech-to-text and text-to-speech models this version
    ///     no longer offers, gives dictation and spoken replies each a notice that the model was replaced and leads to the
    ///     Speech page, once, and that the settings file then holds no model choice, while the other speech choices are
    ///     kept.
    /// </summary>
    [Fact]
    public void SpeechSubsystem_ReplacedModels_EarlierVersionChoices_NoticeOnceAndClearedFromSettingsFile()
    {
        // Arrange: a settings file that names models of the earlier Sherpa-based speech library, and a catalog of this
        // version that does not list them
        var settingsFolder = Path.Combine(_tempRoot, "settings");
        var settings = new SettingsService(settingsFolder);
        settings.Save(new AppSettings
        {
            Speech = new SpeechSettings
            {
                SttModelId = "nemotron-speech-streaming-en-0.6b-560ms-int8-2026-04-25",
                TtsModelId = "vits-piper-en_US-libritts_r-medium",
                CaptureDevice = "USB mic",
                PlaybackDevice = "Desk speakers",
            },
        });
        using var models = CreateModelService();
        var audio = CreateAudioService(["USB mic"], ["Desk speakers"]);
        using var dictation = new DictationService(settings, models, audio, logger: null, findMissingRuntimeFiles: () => []);
        using var speaker = new ReplySpeaker(settings, models, audio, logger: null, findMissingRuntimeFiles: () => []);

        // Act: check dictation and spoken replies, read the settings file as the next run does, and check again
        var dictationNotice = dictation.CheckAvailability();
        var speakerNotice = speaker.CheckAvailability();
        var stored = new SettingsService(settingsFolder).Load().Speech;
        var dictationAgain = dictation.CheckAvailability();
        var speakerAgain = speaker.CheckAvailability();

        // Assert: each gave the notice that leads to the Speech page, the file no longer names the replaced models but
        // keeps the devices, and the next checks say that no model is chosen
        Assert.Equal(DictationAvailabilityReason.ModelReplaced, dictationNotice.Reason);
        Assert.Equal(SpokenReplyAvailabilityReason.ModelReplaced, speakerNotice.Reason);
        Assert.Contains("Speech page", dictationNotice.Message, StringComparison.Ordinal);
        Assert.Contains("Speech page", speakerNotice.Message, StringComparison.Ordinal);
        Assert.Equal(string.Empty, stored.SttModelId);
        Assert.Equal(string.Empty, stored.TtsModelId);
        Assert.Equal("USB mic", stored.CaptureDevice);
        Assert.Equal("Desk speakers", stored.PlaybackDevice);
        Assert.Equal(DictationAvailabilityReason.NoModelChosen, dictationAgain.Reason);
        Assert.Equal(SpokenReplyAvailabilityReason.NoModelChosen, speakerAgain.Reason);
    }

    /// <summary>
    ///     Creates a speech model service over a library catalog in the temporary store with one recognition model
    ///     and one synthesis model that declares a choice.
    /// </summary>
    /// <returns>The service.</returns>
    private SpeechModelService CreateModelService()
    {
        return new SpeechModelService(
            () => new SpeechModelCatalog(new SpeechModelStoreOptions { RootPathOverride = Path.Combine(_tempRoot, "models") }).AddModels(
                SpeechTestData.Model("stt-one", SpeechModelRole.Recognition),
                SpeechTestData.Model("tts-one", SpeechModelRole.Synthesis, SpeechTestData.Choice())));
    }

    /// <summary>
    ///     Creates the real audio device service over a backend that lists the given devices.
    /// </summary>
    /// <param name="capture">The capture device names.</param>
    /// <param name="playback">The playback device names.</param>
    /// <returns>The service.</returns>
    private static AudioDeviceService CreateAudioService(string[] capture, string[] playback)
    {
        return new AudioDeviceService(
            () => capture.Select(SpeechTestData.Capture).ToArray(),
            () => playback.Select(SpeechTestData.Playback).ToArray(),
            () => { });
    }
}
