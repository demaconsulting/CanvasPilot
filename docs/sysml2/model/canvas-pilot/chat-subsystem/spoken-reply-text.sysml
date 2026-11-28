package CanvasPilot_SpokenReplyText {
    private import SoftwareItemMetadata::*;
    private import CanvasPilot_ReplyMarkdown::*;

    part def SpokenReplyText {
        doc /* Turns the Markdown text of a reply of the AI copilot, as it streams in, into sentences that can be read aloud: the words only, with no Markdown symbols, no code, no links, and no file paths. It releases each sentence once when it is finished, holds back text whose meaning can still change, and leaves out what would be read as symbols. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.CanvasPilot/ChatSubsystem/SpokenReplyText.cs");
            testFiles = ("test/DemaConsulting.CanvasPilot.Tests/ChatSubsystem/SpokenReplyTextTests.cs");
            designFiles = ("docs/design/canvas-pilot/chat-subsystem/spoken-reply-text.md");
            verificationFiles = ("docs/verification/canvas-pilot/chat-subsystem/spoken-reply-text.md");
            requirementFiles = ("docs/reqstream/canvas-pilot/chat-subsystem/spoken-reply-text.yaml");
        }

        // Follows the block rules of the Markdown reader, so that a line is a heading, an item, or a fence for both.
        dependency SpokenReplyText to ReplyMarkdown;
    }
}
