### SpokenReplies

#### Verification Approach

`SpokenReplies` is verified with unit tests in `SpokenRepliesViewModelTests.cs` that use a fake `IReplySpeaker`, which
records what it is given and can be made unavailable or made to fail. The speaker button in the chat panel is verified
with `ChatPanelSpokenRepliesTests.cs` and the headless UI tests in `ChatPanelSpokenRepliesViewTests.cs`, which are part
of the `ChatPanel` verification.

#### Test Environment

The standard test environment for unit tests; no speech engine or audio device is required.

#### Acceptance Criteria

- The toggle turns on and is remembered only when speech is available; otherwise it stays off with a notice.
- The notice opens the Speech settings and can be dismissed, and a speaker failure shows it.
- Finished sentences go to the speaker only while the toggle is on, no talk control is held, and the turn is not
  silenced; a completed reply speaks its rest and a stopped or failed one drops it.
- Stopping and starting a turn stop the speech; speaker events from a worker thread are handled on the creating thread.
- The button name, tooltip, and icon follow the state.

#### Test Scenarios

**SpokenRepliesViewModel_IsOn_SetWhenReady_TurnsOnAndRemembers**: The toggle turns on and is stored. This scenario is
tested by SpokenRepliesViewModel_IsOn_SetWhenReady_TurnsOnAndRemembers.

**SpokenRepliesViewModel_IsOn_SetWhenUnavailable_StaysOffAndExplains**: The toggle stays off with a notice. This
scenario is tested by SpokenRepliesViewModel_IsOn_SetWhenUnavailable_StaysOffAndExplains.

**SpokenRepliesViewModel_OpenSpeechSettings_RaisesTheRequestAndClearsTheMessage**: The notice button asks for the
Speech settings. This scenario is tested by
SpokenRepliesViewModel_OpenSpeechSettings_RaisesTheRequestAndClearsTheMessage.

**SpokenRepliesViewModel_SpeakingFailed_ShowsWhatToSetUp**: A failure shows the notice. This scenario is tested by
SpokenRepliesViewModel_SpeakingFailed_ShowsWhatToSetUp.

**SpokenRepliesViewModel_UpdateReply_On_GivesFinishedSentencesToTheSpeaker**: Finished sentences are spoken. This
scenario is tested by SpokenRepliesViewModel_UpdateReply_On_GivesFinishedSentencesToTheSpeaker.

**SpokenRepliesViewModel_UpdateReply_Off_SpeaksNothing**: Nothing is spoken while off. This scenario is tested by
SpokenRepliesViewModel_UpdateReply_Off_SpeaksNothing.

**SpokenRepliesViewModel_UpdateReply_WhileListening_SpeaksNothing**: Nothing is spoken while the user talks. This
scenario is tested by SpokenRepliesViewModel_UpdateReply_WhileListening_SpeaksNothing.

**SpokenRepliesViewModel_EndReply_Completed_SpeaksTheRest**: A completed reply speaks its rest. This scenario is
tested by SpokenRepliesViewModel_EndReply_Completed_SpeaksTheRest.

**SpokenRepliesViewModel_EndReply_StoppedOrFailed_DropsTheUnfinishedSentence**: A stopped or failed reply drops its
rest. This scenario is tested by SpokenRepliesViewModel_EndReply_StoppedOrFailed_DropsTheUnfinishedSentence.

**SpokenRepliesViewModel_StopSpeaking_StopsTheSpeakerAndSilencesTheRestOfTheTurn**: Stop silences the turn. This
scenario is tested by SpokenRepliesViewModel_StopSpeaking_StopsTheSpeakerAndSilencesTheRestOfTheTurn.

**SpokenRepliesViewModel_BeginTurn_StopsSpeechAndTheNextTurnIsSpoken**: A new turn stops speech and is spoken. This
scenario is tested by SpokenRepliesViewModel_BeginTurn_StopsSpeechAndTheNextTurnIsSpoken.

**SpokenRepliesViewModel_IsOn_SetOffWhileSpeaking_StopsAndStaysOn**: The Stop button stops without turning off. This
scenario is tested by SpokenRepliesViewModel_IsOn_SetOffWhileSpeaking_StopsAndStaysOn.

**SpokenRepliesViewModel_SpeakingChanged_FromAWorkerThread_UpdatesOnTheContext**: Events are moved to the creating
thread. This scenario is tested by
SpokenRepliesViewModel_SpeakingChanged_FromAWorkerThread_UpdatesOnTheContext.

**SpokenRepliesViewModel_ButtonNameAndToolTip_FollowTheState**: The name and tooltip follow the state. This scenario is
tested by SpokenRepliesViewModel_ButtonNameAndToolTip_FollowTheState.
