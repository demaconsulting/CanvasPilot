### SpokenReplies

![Chat Structure](ChatSubsystemView.svg)

#### Purpose

`SpokenReplies` is the view model of the speaker button beside the microphone of the chat panel and of the notice that
says what to set up. When the button is on, the new replies of the copilot are read aloud sentence by sentence as they
stream in, so that the user can listen while the picture is made. The unit decides what is spoken and when; the
`ReplySpeaker` unit of the Speech subsystem does the speaking.

#### Data Model

- `IsOn` is whether replies are read aloud; it is kept in the settings through the speaker. Setting it on checks first
  that speech can work, and stays off with a `SetupMessage` when it cannot.
- `IsSpeaking` and `IsListening` follow the speaker and the talk control. While speech plays, the button is a Stop
  button (`ShowStopIcon`); otherwise it shows the speaker on or off (`ShowSpeakerOnIcon`, `ShowSpeakerOffIcon`). The
  `ButtonName` and `ToolTip` follow the state.
- `SetupMessage` and `HasSetupMessage` hold the notice, and `OpenSpeechSettingsCommand` and `DismissSetupCommand` are
  its buttons. `OpenSpeechSettingsRequested` asks the host to open the Speech page of the settings.
- Each reply has its own `SpokenReplyText`, which is always fed so that turning the button on mid-reply speaks only
  what follows.

#### Key Methods

**UpdateReply(reply, textSoFar)**: feeds the text of a reply to its `SpokenReplyText`; each finished sentence goes to
the speaker only while the button is on, the turn is not silenced, and the talk control is not held.

**EndReply(reply, completed)**: for a completed reply, speaks the rest; for a stopped or failed reply, drops the
unfinished sentence.

**BeginTurn()**: stops the speech of the last turn and lets the new turn be spoken.

**StopSpeaking()**: stops the speaker at once and silences the rest of the turn.

**PrepareAsync()**: lets the speaker load its engine in the background so that the first sentence is not late.

**Dispose()**: leaves the events of the speaker.

#### Error Handling

A speaker failure arrives as an event and is shown as the setup notice; the unit never throws it into the chat. A
failure to prepare is logged without any spoken text. Events of the speaker are moved to the thread that created
the view model.

#### Dependencies

- `SpokenReplyText`: the sentences to speak.
- `ReplySpeaker`, through `IReplySpeaker`: the speech, the stored choice, and the availability.
- `RollingFileLogger`: metadata of problems.
- CommunityToolkit.Mvvm: change notification and commands.

#### Callers

- `ChatPanel` creates it, feeds it the replies as they stream, and calls `StopSpeaking` when the user talks, sends a
  message, stops the turn, clears the history, or changes the project.
