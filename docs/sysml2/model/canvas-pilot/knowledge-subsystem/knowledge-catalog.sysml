package CanvasPilot_KnowledgeCatalog {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;

    part def KnowledgeCatalog {
        doc /* Builds the catalog of knowledge cards of the application from the help cards of CanvasNet and the cards of CanvasPilot that are embedded in the application, and leaves out the cards about what the host program controls. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.CanvasPilot/KnowledgeSubsystem/KnowledgeCatalog.cs"
            );
            testFiles = ("test/DemaConsulting.CanvasPilot.Tests/KnowledgeSubsystem/KnowledgeCatalogTests.cs");
            designFiles = ("docs/design/canvas-pilot/knowledge-subsystem/knowledge-catalog.md");
            verificationFiles = ("docs/verification/canvas-pilot/knowledge-subsystem/knowledge-catalog.md");
            requirementFiles = ("docs/reqstream/canvas-pilot/knowledge-subsystem/knowledge-catalog.yaml");
        }

        // Reads the help cards of the library and imports its source into the source of the cards of the application.
        dependency KnowledgeCatalog to OtsDependencies::CanvasNet;

        // Holds the cards as a catalog, checks them, and leaves cards out by identifier.
        dependency KnowledgeCatalog to OtsDependencies::HelpCards;
    }
}
