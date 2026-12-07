### ReplySpeaker

#### Verification Approach

`ReplySpeaker` is verified with unit tests in `ReplySpeakerTests.cs`. The settings, the model service, and the audio
device service are fakes that record what they are asked and can be made to fail; the engine, the session, and the
device are fakes in `ReplySpeakerTestSupport.cs`, so no voice is made and no sound is played. The tests wait on events,
not on time.

#### Test Environment

The standard test environment for unit tests; no model, audio device, or display is required.

#### Acceptance Criteria

- Texts are spoken in order, joined when they wait, and `Speak` returns before the speech ends.
- The chosen speaker, parameters, and playback device are used, and the spoken text is never logged.
- The engine is reused and is loaded or bound again when the model, speaker, or device changes.
- `Stop` ends the session, drops the queue, and reports that speech ended; `Dispose` releases everything.
- Failures of playback, a stale device, and an engine that cannot load are reported with the next `Speak` still working.
- The choice is stored in and read from the settings.
- `CheckAvailability` explains each missing piece, in order, without loading anything, and reports ready when all are
  present.

#### Test Scenarios

**ReplySpeaker_Speak_TwoTexts_AreSpokenInOrder**: Two texts are spoken in order. This scenario is tested by
ReplySpeaker_Speak_TwoTexts_AreSpokenInOrder.

**ReplySpeaker_Speak_TextsQueuedWhileSpeaking_AreSpokenTogetherNext**: Waiting texts are joined. This scenario is
tested by ReplySpeaker_Speak_TextsQueuedWhileSpeaking_AreSpokenTogetherNext.

**ReplySpeaker_Speak_ReturnsBeforeSpeechEnds**: `Speak` does not wait. This scenario is tested by
ReplySpeaker_Speak_ReturnsBeforeSpeechEnds.

**ReplySpeaker_Speak_UsesTheChosenSpeakerParametersAndPlaybackDevice**: The settings are used. This scenario is tested
by ReplySpeaker_Speak_UsesTheChosenSpeakerParametersAndPlaybackDevice.

**ReplySpeaker_Speak_NeverWritesTheTextToTheLog**: The log holds no spoken text. This scenario is tested by
ReplySpeaker_Speak_NeverWritesTheTextToTheLog.

**ReplySpeaker_Speak_SecondReply_ReusesTheLoadedEngine**: The engine is loaded once. This scenario is tested by
ReplySpeaker_Speak_SecondReply_ReusesTheLoadedEngine.

**ReplySpeaker_Speak_ChangedModelSpeakerOrDevice_LoadsOrBindsAgain**: A change loads or binds again. This scenario is
tested by ReplySpeaker_Speak_ChangedModelSpeakerOrDevice_LoadsOrBindsAgain.

**ReplySpeaker_Stop_WhileSpeaking_StopsTheSessionDropsTheQueueAndReportsNotSpeaking**: `Stop` ends the speech. This
scenario is tested by ReplySpeaker_Stop_WhileSpeaking_StopsTheSessionDropsTheQueueAndReportsNotSpeaking.

**ReplySpeaker_IsSpeaking_FromFirstTextToTheEnd_RaisesSpeakingChanged**: The speaking state is reported. This scenario
is tested by ReplySpeaker_IsSpeaking_FromFirstTextToTheEnd_RaisesSpeakingChanged.

**ReplySpeaker_Speak_PlaybackFails_ReportsTheFailureAndTheNextSpeakWorks**: A playback failure is reported. This
scenario is tested by ReplySpeaker_Speak_PlaybackFails_ReportsTheFailureAndTheNextSpeakWorks.

**ReplySpeaker_Speak_StaleDevice_RetriesWithANewDevice**: A stale device is created again. This scenario is tested by
ReplySpeaker_Speak_StaleDevice_RetriesWithANewDevice.

**ReplySpeaker_Speak_EngineCannotLoad_ReportsWhy**: An engine that cannot load is explained. This scenario is tested
by ReplySpeaker_Speak_EngineCannotLoad_ReportsWhy.

**ReplySpeaker_IsEnabled_Set_IsStoredInTheSettings**: The choice is stored. This scenario is tested by
ReplySpeaker_IsEnabled_Set_IsStoredInTheSettings.

**ReplySpeaker_IsEnabled_ReadsTheStoredChoice**: The stored choice is read. This scenario is tested by
ReplySpeaker_IsEnabled_ReadsTheStoredChoice.

**ReplySpeaker_Dispose_WhileSpeaking_StopsAndReleasesSessionDeviceAndEngine**: `Dispose` releases everything. This
scenario is tested by ReplySpeaker_Dispose_WhileSpeaking_StopsAndReleasesSessionDeviceAndEngine.

**ReplySpeaker_CheckAvailability_NoModelChosen_ExplainsAndLoadsNothing**: No model is explained. This scenario is
tested by ReplySpeaker_CheckAvailability_NoModelChosen_ExplainsAndLoadsNothing.

**ReplySpeaker_CheckAvailability_ModelNotDownloaded_Explains**: A model that is not downloaded is explained. This
scenario is tested by ReplySpeaker_CheckAvailability_ModelNotDownloaded_Explains.

**ReplySpeaker_CheckAvailability_ReplacedModel_NoticeOnceAndClearsChoice**: The settings name a text-to-speech model of
an earlier version that the catalog does not list. The first check reports that the model was replaced, with a notice
that names the Speech page; the stale choice and its parameter values are cleared while the other speech settings are
kept; the second check says that no model is chosen; and no engine is loaded. This scenario is tested by
ReplySpeaker_CheckAvailability_ReplacedModel_NoticeOnceAndClearsChoice.

**ReplySpeaker_PrepareAsync_ReplacedModel_KeepsChoiceUntilTheNoticeIsShown**: The settings read replies aloud with a
text-to-speech model of an earlier version that the catalog does not list. Preparing reports that the model was
replaced but keeps the stale choice; the first reply that is spoken reports the replacement through the failure event
and clears the choice, the second reports that no model is chosen, the choice to read replies aloud is kept, and no
engine is loaded. This scenario is tested by
ReplySpeaker_PrepareAsync_ReplacedModel_KeepsChoiceUntilTheNoticeIsShown.

**ReplySpeaker_CheckAvailability_NoPlaybackDevice_Explains**: No playback device is explained. This scenario is tested
by ReplySpeaker_CheckAvailability_NoPlaybackDevice_Explains.

**ReplySpeaker_CheckAvailability_EverythingSetUp_IsReady**: A complete setup is ready. This scenario is tested by
ReplySpeaker_CheckAvailability_EverythingSetUp_IsReady.

**ReplySpeaker_CheckAvailability_RuntimeFilesMissing_ExplainsWithoutLoading**: Missing native files are explained. This
scenario is tested by ReplySpeaker_CheckAvailability_RuntimeFilesMissing_ExplainsWithoutLoading.
