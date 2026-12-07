package CanvasPilot_ReplySpeaker {
    private import SoftwareItemMetadata::*;
    private import CanvasPilot_AudioDeviceService::*;
    private import CanvasPilot_DictationService::*;
    private import CanvasPilot_RollingFileLogger::*;
    private import CanvasPilot_SettingsService::*;
    private import CanvasPilot_SpeechModelService::*;
    private import OtsDependencies::*;

    part def ReplySpeaker {
        doc /* Reads the replies of the AI copilot aloud: it queues the texts it is given and speaks them on a worker thread with the text-to-speech model, its speaker setting, and the playback device chosen in the settings, joining the texts that wait into one, loads the speech engine once and keeps it, stops at once when asked, keeps the choice of whether replies are read aloud in the settings, says whether replies can be read aloud and why not, and reports every state in which speech cannot work as a result or an event with an explanation and never as an exception. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.CanvasPilot/SpeechSubsystem/IReplySpeaker.cs",
                "src/DemaConsulting.CanvasPilot/SpeechSubsystem/ReplySpeaker.cs"
            );
            testFiles = (
                "test/DemaConsulting.CanvasPilot.Tests/SpeechSubsystem/ReplySpeakerTestSupport.cs",
                "test/DemaConsulting.CanvasPilot.Tests/SpeechSubsystem/ReplySpeakerTests.cs"
            );
            designFiles = ("docs/design/canvas-pilot/speech-subsystem/reply-speaker.md");
            verificationFiles = ("docs/verification/canvas-pilot/speech-subsystem/reply-speaker.md");
            requirementFiles = ("docs/reqstream/canvas-pilot/speech-subsystem/reply-speaker.yaml");
        }

        // Reads the model, speaker, and device that are chosen, stores whether replies are read aloud, and clears a stored
        // model that a new version replaced.
        dependency ReplySpeaker to SettingsService;

        // Lists the models and loads the speech engine of the chosen model.
        dependency ReplySpeaker to SpeechModelService;

        // Lists the speakers and creates the playback device.
        dependency ReplySpeaker to AudioDeviceService;

        // Checks that the native speech files are present before an engine is loaded, and clears a replaced model.
        dependency ReplySpeaker to DictationService;

        // Reports problems, never the spoken text, to the application log.
        dependency ReplySpeaker to RollingFileLogger;

        // Synthesizes and plays the speech.
        dependency ReplySpeaker to OtsDependencies::Speech;
    }
}
