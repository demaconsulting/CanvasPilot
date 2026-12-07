### ReplySpeaker

![Speech Structure](SpeechSubsystemView.svg)

#### Purpose

`ReplySpeaker` reads the replies of the copilot aloud with the text-to-speech model, the speaker, and the playback
device that are chosen in the settings. It is the counterpart of `DictationService`: one listens, the other speaks. It
is behind the `IReplySpeaker` contract so that the chat can be tested without a voice.

#### Data Model

- `IsEnabled` is whether replies are read aloud; it is stored in the settings.
- `IsSpeaking` is true from the first text to the end of the speech; `SpeakingChanged` is raised when it changes.
- A queue holds the texts that wait, and one worker speaks them. Texts that wait while one plays are joined into one.
- The speech engine is loaded once for each combination of model and settings and is reused.
- `SpokenReplyAvailability` is a `Reason` (`Available`, `NoModelChosen`, `ModelNotInstalled`, `SpeechRuntimeMissing`,
  `NoPlaybackDevice`, `EngineUnavailable`, or `ModelReplaced`) and a `Message` that says what to do. `SpeakingFailed`
  carries it.

#### Key Methods

**CheckAvailability()**: says whether speech can work, in the order model chosen, model downloaded, native speech files
present, and a playback device; it loads nothing. A chosen model that a catalog which could be read does not list at all
was replaced by a new version of the application: the check returns `ModelReplaced` with a notice that a new model must
be chosen and downloaded on the Speech page, and clears the stale choice and its parameter values with
`DictationService.ForgetReplacedModel`, so that the notice is given once. A reply that is spoken over such a model
reports the same reason through `SpeakingFailed` and clears the choice, unless the reply was stopped. `PrepareAsync`
returns `ModelReplaced` but keeps the stale choice, because the chat panel prepares when it is shown and does not show
the answer; the stale choice keeps the notice pending until a check or a reply shows it. The speaker button shows the
notice with its *Open Speech settings* action, and neither its state nor the stored choice to read replies aloud is
changed.

**PrepareAsync(ct)**: loads the engine in the background.

**Speak(text)**: queues the text and returns at once. The worker speaks it with the chosen speaker and parameters on
the chosen playback device; a stale device is created again and the text is tried once more.

**Stop()**: stops the playing session, drops the queue, and reports that speech has ended; it does not wait.

**Dispose()**: stops the speech and releases the session, the device, and the engine.

#### Error Handling

A state in which speech cannot work is a result of `CheckAvailability` or a `SpeakingFailed` event with an
explanation, never an exception. A failure of playback does not stop the next `Speak`. The spoken text is never
written to the log.

#### Dependencies

- `SettingsService`: model, speaker, device, and the stored choice; a replaced model is cleared through `Update`.
- `SpeechModelService`: the models and the engine.
- `AudioDeviceService`: the speakers and the playback device.
- `DictationService`: the check of the native speech files and the clearing of a replaced model.
- The Speech OTS library: synthesis and playback.
- `RollingFileLogger`: metadata of problems.

#### Callers

- `SpokenReplies` speaks, stops, and reads the availability through `IReplySpeaker`.
- `ApplicationComposition` creates it.
