package CanvasPilot_SpokenReplies {
    private import SoftwareItemMetadata::*;
    private import CanvasPilot_ReplySpeaker::*;
    private import CanvasPilot_RollingFileLogger::*;
    private import CanvasPilot_SpokenReplyText::*;
    private import OtsDependencies::*;

    part def SpokenReplies {
        doc /* The view model of the speaker button of the chat panel and of the notice of what to set up: it keeps whether the replies are read aloud, turns on only when replies can be read aloud and otherwise says what to set up with a way to open the Speech page of the settings, gives the reply speaker each finished sentence of a reply as the reply streams while the toggle is on, makes the button a Stop button while speech plays, stops the speech when told to and speaks nothing of a silenced turn or while the user holds the talk control, and follows the speaking state of the speaker on the thread of the user interface. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.CanvasPilot/ChatSubsystem/SpokenRepliesViewModel.cs");
            testFiles = (
                "test/DemaConsulting.CanvasPilot.Tests/ChatSubsystem/SpokenRepliesTestSupport.cs",
                "test/DemaConsulting.CanvasPilot.Tests/ChatSubsystem/SpokenRepliesViewModelTests.cs"
            );
            designFiles = ("docs/design/canvas-pilot/chat-subsystem/spoken-replies.md");
            verificationFiles = ("docs/verification/canvas-pilot/chat-subsystem/spoken-replies.md");
            requirementFiles = ("docs/reqstream/canvas-pilot/chat-subsystem/spoken-replies.yaml");
        }

        // Turns the text of each reply into sentences to speak.
        dependency SpokenReplies to SpokenReplyText;

        // Speaks the sentences, stops the speech, keeps the choice, and says whether replies can be read aloud.
        dependency SpokenReplies to ReplySpeaker;

        // Reports a failure to prepare the speech, never the spoken text, to the application log.
        dependency SpokenReplies to RollingFileLogger;

        // Notifies the button and the notice of changes of the state.
        dependency SpokenReplies to OtsDependencies::CommunityToolkitMvvm;
    }
}
